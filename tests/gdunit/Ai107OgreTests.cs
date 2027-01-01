using System;
using GdUnit4;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI107-OGRE: pure vanilla 1.4.6.2 AI_107 tests for Ogre 576/577.
/// </summary>
[TestSuite]
public partial class Ai107OgreTests
{
    private static Boss.Ai107OgreState MakeState(
        float cx = 200f, float cy = 200f, float vx = 0f, float vy = 0f,
        float ai0 = 0f, float ai1 = 0f, float localAi3 = 60f,
        float localAi0 = 0f, int direction = 1) => new()
        {
            PositionXPx = cx - Boss.Ai107OgreHalfWidthPx,
            PositionYPx = cy - Boss.Ai107OgreHalfHeightPx,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Rotation = 0f,
            Direction = direction,
            DirectionY = 1,
            SpriteDirection = direction,
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = localAi0,
            LocalAi1 = 0f,
            LocalAi2 = 0f,
            LocalAi3 = localAi3,
            Alpha = localAi3 == 0f ? 255f : 0f,
        };

    private static Boss.Ai107OgreContext MakeCtx(
        bool alive = true, float tx = 600f, float ty = 200f,
        bool canHit = true, bool onGround = true,
        bool blockedX = false) => new()
        {
            TargetAlive = alive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetPositionYPx = ty - 21f,
            TargetHeightPx = 42f,
            CanHitCenter = canHit,
            CanHitBox = canHit,
            CanHitBoxLine = canHit,
            OnGround = onGround,
            SolidBlocked = false,
            BlockedX = blockedX,
            TargetHitboxIntersects = false,
            JustHit = false,
        };

    private static int FixedInt(int _min, int _max) => 1;
    private static float HalfFloat() => 0.5f;

    [TestCase]
    [RequireGodotRuntime]
    public void OgreAi107PortalFadeAlphaSoundAndRoarMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, localAi3: 0f);
        var ctx = MakeCtx(tx: 1400f, canHit: true);
        var ev = new Boss.Ai107OgreEvents();
        var ticks = 0;
        int portalTick = -1;
        int alpha255Tick = -1;
        int maxFadeDust = 0;
        float firstAlpha = -1f;
        for (int i = 0; i < 65; i++)
        {
            state = Boss.StepAi107Ogre(state, ctx, FixedInt, HalfFloat, ref ev);
            ticks++;
            if (ev.FadeDustCount > maxFadeDust) maxFadeDust = ev.FadeDustCount;
            if (ticks == 1)
            {
                firstAlpha = state.Alpha;
                AssertBool(ev.PortalSoundAt30).IsFalse();
                AssertBool(ev.FadeDustCount == 0).IsTrue();
            }
            if (ev.PortalSoundAt30) portalTick = ticks;
            if (state.LocalAi3 == 0f && state.Alpha == 255f)
                alpha255Tick = ticks;
        }
        AssertFloat(firstAlpha).IsEqual(250f);
        AssertInt(alpha255Tick).IsEqual(-1);
        AssertInt(portalTick).IsEqual(31);
        AssertFloat(state.LocalAi3).IsEqual(60f);
        AssertFloat(state.Alpha).IsEqual(0f);
        // Fade dust count is (int)localAI3 / 10 with maxValue 1 for Ogre.
        AssertInt(maxFadeDust).IsEqual(6);

        // Roar roll 0 / 700 during target update emits DD2_OgreRoar event.
        var roarState = MakeState(cx: 200f, cy: 200f, localAi3: 60f);
        var roarEv = new Boss.Ai107OgreEvents();
        roarState = Boss.StepAi107Ogre(roarState, MakeCtx(tx: 1400f, canHit: true),
            (min, max) => 0, HalfFloat, ref roarEv);
        AssertBool(roarEv.RoarSound).IsTrue();

        // Roll 1 does not roar.
        roarState = MakeState(cx: 200f, cy: 200f, localAi3: 60f);
        roarEv = new Boss.Ai107OgreEvents();
        roarState = Boss.StepAi107Ogre(roarState, MakeCtx(tx: 1400f, canHit: true),
            (min, max) => 1, HalfFloat, ref roarEv);
        AssertBool(roarEv.RoarSound).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OgreAi107GroundPoundJumpSoundAndProjectile683TimingMatchVanilla()
    {
        var state = MakeState(cx: 200f, cy: 200f, localAi3: 60f);
        var ctx = MakeCtx(tx: 400f, ty: 200f);
        var ev = new Boss.Ai107OgreEvents();
        int attackTick = -1, launchTick = -1, soundTick = -1, fireTick = -1;
        bool fired = false;
        int fireId = 0;
        int dmgClassic = 0, dmgExpert = 0;
        float originX = 0, originY = 0, velX = 0, velY = 0;
        float initialY = Boss.Ai107OgreCenterY(state);
        for (int tick = 1; tick <= 200 && !fired; tick++)
        {
            bool grounded = state.VelocityYPx == 0f &&
                MathF.Abs(Boss.Ai107OgreCenterY(state) - initialY) < 0.01f;
            ctx.OnGround = grounded;
            state = Boss.StepAi107Ogre(state, ctx, FixedInt, HalfFloat, ref ev);
            // Simulate floor collision at initial center Y.
            float cy = Boss.Ai107OgreCenterY(state);
            if (cy >= initialY && state.VelocityYPx >= 0f)
            {
                state.PositionYPx = initialY - Boss.Ai107OgreHalfHeightPx;
                state.VelocityYPx = 0f;
            }
            if (ev.AttackStarted && ev.AttackState == 2) attackTick = tick;
            if (ev.GroundPoundLaunch) launchTick = tick;
            if (ev.GroundPoundSound) soundTick = tick;
            if (ev.ThrowProjectile)
            {
                fired = true;
                fireTick = tick;
                fireId = ev.ProjectileId;
                dmgClassic = ev.ProjectileDamageClassic;
                dmgExpert = ev.ProjectileDamageExpert;
                originX = ev.ProjectileOriginXPx;
                originY = ev.ProjectileOriginYPx;
                velX = ev.ProjectileVelocityXPx;
                velY = ev.ProjectileVelocityYPx;
            }
        }
        AssertInt(attackTick).IsEqual(1);
        AssertBool(launchTick > attackTick).IsTrue();
        AssertBool(soundTick > launchTick)
            .OverrideFailureMessage("Ground pound sound fires after landing at ai0==40")
            .IsTrue();
        AssertBool(fireTick > soundTick)
            .OverrideFailureMessage("Projectile 683 fires at ai0==36 after landing/sound")
            .IsTrue();
        AssertInt(fireId).IsEqual(683);
        AssertInt(dmgClassic).IsEqual(60);
        AssertInt(dmgExpert).IsEqual(40);
        AssertInt(Boss.ResolveAi107OgreProjectileDamage(
            dmgClassic, dmgExpert, "Classic")).IsEqual(60);
        AssertInt(Boss.ResolveAi107OgreProjectileDamage(
            dmgClassic, dmgExpert, "Expert")).IsEqual(40);
        AssertInt(Boss.ResolveAi107OgreProjectileDamage(
            dmgClassic, dmgExpert, "Master")).IsEqual(40);
        // Aim center = (200,200) + (-direction*20, 61) = (180,261); spawn adds
        // normalized aim * 11 * num18(1) along the aimed line.
        AssertFloat(originY).IsLess(261f);
        AssertFloat(originX).IsGreater(180f);
        AssertFloat(velX).IsGreater(0f);
        AssertFloat(velY).IsLess(0f);
        // Speed 11 px/tick with zero spread (nextFloat 0.5 -> random 0).
        float speed = MathF.Sqrt(velX * velX + velY * velY);
        AssertFloat(speed).IsEqualApprox(11f, 0.01f);
        AssertFloat(originX).IsEqualApprox(180f + velX, 0.01f);
        AssertFloat(originY).IsEqualApprox(261f + velY, 0.01f);
        AssertFloat(state.Ai1).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OgreAi107RockSpitProjectile676TimingAndDamageMatchVanilla()
    {
        // Distance 600 > 430 selects ai1=1 rock spit; c(1) range 1000.
        var state = MakeState(cx: 200f, cy: 200f, localAi3: 60f);
        var ctx = MakeCtx(tx: 800f, ty: 200f);
        var ev = new Boss.Ai107OgreEvents();
        int attackTick = -1, soundTick = -1, fireTick = -1;
        bool fired = false;
        int fireId = 0;
        int dmgClassic = 0, dmgExpert = 0;
        float originX = 0, originY = 0, velX = 0, velY = 0;
        for (int tick = 1; tick <= 130 && !fired; tick++)
        {
            state = Boss.StepAi107Ogre(state, ctx, FixedInt, HalfFloat, ref ev);
            AssertBool(ev.GroundPoundLaunch).IsFalse();
            if (ev.AttackStarted && ev.AttackState == 1) attackTick = tick;
            if (ev.SpitSound) soundTick = tick;
            if (ev.ThrowProjectile)
            {
                fired = true;
                fireTick = tick;
                fireId = ev.ProjectileId;
                dmgClassic = ev.ProjectileDamageClassic;
                dmgExpert = ev.ProjectileDamageExpert;
                originX = ev.ProjectileOriginXPx;
                originY = ev.ProjectileOriginYPx;
                velX = ev.ProjectileVelocityXPx;
                velY = ev.ProjectileVelocityYPx;
            }
        }
        AssertInt(attackTick).IsEqual(1);
        AssertBool(soundTick > attackTick).IsTrue();
        AssertBool(fireTick > soundTick).IsTrue();
        AssertInt(fireId).IsEqual(676);
        AssertInt(dmgClassic).IsEqual(40);
        AssertInt(dmgExpert).IsEqual(30);
        // Origin center + (direction*30, -70) = (230,130); spawn one aimed
        // velocity unit ahead; aimed lead drops Y by abs(dx)*0.1 and speed is
        // the shared default num10=11.
        AssertFloat(velX).IsGreater(0f);
        AssertFloat(velY).IsGreater(0f);
        float speed = MathF.Sqrt(velX * velX + velY * velY);
        AssertFloat(speed).IsEqualApprox(11f, 0.01f);
        AssertFloat(originX).IsEqualApprox(230f + velX, 0.01f);
        AssertFloat(originY).IsEqualApprox(130f + velY, 0.01f);
        AssertFloat(velY).IsEqualApprox(13f * 11f / MathF.Sqrt(570f * 570f + 13f * 13f), 0.01f);
        AssertBool(state.Ai0 > 0f).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OgreAi107MeleeCooldownMovementRampAndPortalTeleportMatchVanilla()
    {
        // Melee state 0 after cooldown: ai0 increments from -10 at +1/tick,
        // then triggers ai0=44 and decrements to 43 on that tick; sound at ai0==40.
        var state = MakeState(cx: 200f, cy: 200f, ai0: -10f, ai1: 0f,
            localAi3: 60f, localAi0: 200f);
        var ctx = MakeCtx(tx: 300f, ty: 200f);
        var ev = new Boss.Ai107OgreEvents();
        int attackTick = -1, soundTick = -1;
        for (int tick = 1; tick <= 25; tick++)
        {
            state = Boss.StepAi107Ogre(state, ctx, FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted)
            {
                attackTick = tick;
                AssertInt(ev.AttackState).IsEqual(0);
            }
            if (ev.MeleeSound) soundTick = tick;
        }
        AssertInt(attackTick).IsEqual(10);
        AssertInt(soundTick).IsEqual(14);
        AssertFloat(state.Ai0).IsEqual(28f);

        // Movement ramp while not attacking: velocity += .07 toward direction,
        // clamped to num23=1; excess damps by .8.
        var move = MakeState(cx: 200f, cy: 200f, localAi3: 60f, vx: 0f);
        var moveEv = new Boss.Ai107OgreEvents();
        move = Boss.StepAi107Ogre(move, MakeCtx(tx: 2200f, canHit: true),
            FixedInt, HalfFloat, ref moveEv);
        AssertFloat(move.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);
        AssertInt(move.Direction).IsEqual(1);
        move.VelocityXPx = 2f;
        move = Boss.StepAi107Ogre(move, MakeCtx(tx: 2200f, canHit: true),
            FixedInt, HalfFloat, ref moveEv);
        AssertFloat(move.VelocityXPx).IsEqualApprox(1.6f, 0.0001f);

        // Opposite-direction movement damps toward -1 when exceeding speed cap.
        move = MakeState(cx: 200f, cy: 200f, localAi3: 60f, localAi0: 100f,
            vx: 0.8f, direction: -1, ai0: -100f);
        move = Boss.StepAi107Ogre(move, MakeCtx(tx: 0f, canHit: true),
            FixedInt, HalfFloat, ref moveEv);
        AssertInt(move.Direction).IsEqual(-1);
        AssertFloat(move.VelocityXPx).IsEqualApprox(0.73f, 0.0001f);

        // Blocked for 30 ticks triggers Ogre portal teleport +192 px and flying state.
        var stuck = MakeState(cx: 200f, cy: 200f, localAi3: 60f);
        var stuckEv = new Boss.Ai107OgreEvents();
        for (int i = 0; i < 30; i++)
        {
            stuck = Boss.StepAi107Ogre(stuck, MakeCtx(alive: false, blockedX: true),
                FixedInt, HalfFloat, ref stuckEv);
            if (!stuckEv.TeleportPortal)
            {
                // Wall collision keeps X pinned and zeroes velocity each tick.
                stuck.PositionXPx = 200f - Boss.Ai107OgreHalfWidthPx;
                stuck.VelocityXPx = 0f;
            }
        }
        AssertBool(stuckEv.TeleportPortal).IsTrue();
        AssertBool(stuck.NoTileCollide).IsTrue();
        AssertBool(stuck.NoGravity).IsTrue();
        AssertFloat(Boss.Ai107OgreCenterX(stuck)).IsEqualApprox(392f, 0.01f);
    }
}
