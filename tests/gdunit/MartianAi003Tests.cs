using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-MARTIAN-GROUND: pure tests for vanilla AI_003 branches used by
/// Martian Madness NPC 381/382/383/385/386/389/391.
/// </summary>
[TestSuite]
public partial class MartianAi003Tests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool onFloor = true, bool moved = true, bool justHit = false,
        float horizDist = 500f, float vertDelta = 0f,
        float targetCenterDist = 500f, bool doorAhead = false,
        bool martianAttackLos = false, bool martianCloseLos = false,
        bool engineerCapReached = false, bool expertJump = false,
        int startJitterX = 0, int startJitterY = 0,
        int fireJitterX = 0, int fireJitterY = 0,
        int fireScaleX = 100, int fireScaleY = 100,
        int gigaRoll = 0)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            TargetCenterDistancePx = targetCenterDist,
            DoorAhead = doorAhead,
            ExpertJumpAvailable = expertJump,
            ExpertMode = expertJump,
            MartianAttackLineOfSight = martianAttackLos,
            MartianCloseLineOfSight = martianCloseLos,
            EngineerTurretCapReached = engineerCapReached,
            MartianAimStartJitterXPx = startJitterX,
            MartianAimStartJitterYPx = startJitterY,
            MartianAimFireJitterXPx = fireJitterX,
            MartianAimFireJitterYPx = fireJitterY,
            MartianAimFireScaleXPercent = fireScaleX,
            MartianAimFireScaleYPercent = fireScaleY,
            GigaZapperCooldownRoll = gigaRoll,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MartianProfilesAndSpeedBranchesMatchVanilla()
    {
        var scrambler = Enemy.ResolveAi003FighterProfile("MartianEnemy_381");
        AssertBool(scrambler.Valid).IsTrue();
        AssertBool(scrambler.HasMartianRanged).IsTrue();
        AssertBool(scrambler.SkipStuckWhileAttacking).IsTrue();
        AssertBool(scrambler.DoorPushAllowed).IsFalse();
        AssertFloat(scrambler.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(scrambler.AccelPx).IsEqual(0.5f);
        AssertFloat(scrambler.Drag).IsEqual(0.8f);
        AssertFloat(scrambler.MartianRangedFireSpeedPx).IsEqual(11f);

        var gunner = Enemy.ResolveAi003FighterProfile("RayGunner");
        AssertBool(gunner.HasMartianRanged).IsTrue();
        AssertFloat(gunner.MartianRangedFireSpeedPx).IsEqual(7f);

        var officer = Enemy.ResolveAi003FighterProfile("MartianOfficer");
        AssertFloat(officer.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(officer.AccelPx).IsEqual(0.07f);
        AssertFloat(officer.Drag).IsEqual(0.8f);
        AssertBool(officer.DoorPushAllowed).IsFalse();

        var grunt = Enemy.ResolveAi003FighterProfile("MartianEnemy_385");
        AssertFloat(grunt.BaseMaxSpeedPx).IsEqual(1.8f);
        AssertBool(grunt.DoorPushAllowed).IsTrue();
        AssertBool(grunt.HasMartianCloseJump).IsTrue();

        var engineer = Enemy.ResolveAi003FighterProfile("MartianEngineer");
        AssertBool(engineer.HasMartianEngineer).IsTrue();
        AssertFloat(engineer.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(engineer.AccelPx).IsEqual(0.15f);
        AssertFloat(engineer.Drag).IsEqual(0.7f);
        AssertBool(engineer.DoorPushAllowed).IsFalse();

        var giga = Enemy.ResolveAi003FighterProfile("GigaZapper");
        AssertFloat(giga.BaseMaxSpeedPx).IsEqual(2.25f);
        AssertBool(giga.HasGigaZapper).IsTrue();
        AssertBool(giga.HasMartianCloseJump).IsTrue();
        AssertBool(giga.DoorPushAllowed).IsTrue();

        var scutlix = Enemy.ResolveAi003FighterProfile("Scutlix");
        AssertFloat(scutlix.BaseMaxSpeedPx).IsEqual(5f);
        AssertFloat(scutlix.AccelPx).IsEqual(0.25f);
        AssertFloat(scutlix.Drag).IsEqual(0.7f);
        AssertBool(scutlix.DoorPushAllowed).IsFalse();

        // Standard acceleration branches.
        var gruntState = Enemy.StepAi003FighterState(State(), grunt,
            Ctx(horizDist: 500f));
        AssertFloat(gruntState.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        var scutlixState = Enemy.StepAi003FighterState(State(), scutlix,
            Ctx(horizDist: 500f));
        AssertFloat(scutlixState.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);

        // 381/382 ranged branch always runs its 2/.5/.8 movement.
        var rangedState = Enemy.StepAi003FighterState(State(), scrambler,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(rangedState.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ranged381And382AttackStartFireJitterAndCooldown()
    {
        var scrambler = Enemy.ResolveAi003FighterProfile("MartianEnemy_381");
        var gunner = Enemy.ResolveAi003FighterProfile("MartianEnemy_382");

        // Attack start: lead 10% upward (Godot +Y), direction code 3 for
        // horizontal aim, cycle 80, horizontal velocity halved, then flag17
        // movement accelerates +0.5.
        var s = Enemy.StepAi003FighterState(State(), scrambler,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(s.Ai2).IsEqual(3f);
        AssertFloat(s.Ai1).IsEqual(80f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertBool(s.ShotTriggered).IsFalse();

        // Fire tick after decrement 41 -> 40: 381 speed 11, no lead at fire,
        // aim from the caster point 6 px screen-down (Godot -Y), so a target
        // at the same center height is 6 px above the muzzle.
        s = State(ai1: 41f, ai2: 3f);
        s = Enemy.StepAi003FighterState(s, scrambler,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertBool(s.ShotTriggered).IsTrue();
        AssertFloat(s.Ai1).IsEqual(40f);
        double len381 = System.Math.Sqrt(300.0 * 300.0 + 6.0 * 6.0);
        float vx381 = (float)(300.0 / len381 * 11.0);
        float vy381 = (float)(6.0 / len381 * 11.0);
        AssertFloat(s.RangedShotVelocityPx.X).IsEqualApprox(vx381, 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Y).IsEqualApprox(vy381, 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Length()).IsEqualApprox(11f, 0.001f);
        // Shot origin is caster offset + one tick of velocity.
        AssertFloat(s.RangedShotOffsetPx.X).IsEqualApprox(vx381, 0.001f);
        AssertFloat(s.RangedShotOffsetPx.Y).IsEqualApprox(-6f + vy381, 0.001f);
        AssertFloat(s.Ai2).IsEqual(3f);

        // 382 fire speed 7 from the same 6 px screen-down caster point.
        var g = State(ai1: 41f, ai2: 3f);
        g = Enemy.StepAi003FighterState(g, gunner,
            Ctx(horizDist: 300f, targetCenterDist: 300f));
        AssertBool(g.ShotTriggered).IsTrue();
        double len382 = System.Math.Sqrt(300.0 * 300.0 + 6.0 * 6.0);
        float vy382 = (float)(6.0 / len382 * 7.0);
        AssertFloat(g.RangedShotVelocityPx.Length()).IsEqualApprox(7f, 0.001f);
        AssertFloat(g.RangedShotOffsetPx.Y).IsEqualApprox(-6f + vy382, 0.001f);

        // 381/382 fire jitter: (-100..100)*0.4 on X and screen-down Y, then
        // x(85..115)*0.01. Base screen-down is -6 (target above muzzle);
        // X=+50, jitterY=-50*0.4=-20 -> -26 -> Godot +Y.
        s = State(ai1: 41f, ai2: 3f);
        s = Enemy.StepAi003FighterState(s, scrambler,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                fireJitterX: 50, fireJitterY: -50));
        double len = System.Math.Sqrt(320.0 * 320.0 + 26.0 * 26.0);
        AssertFloat(s.RangedShotVelocityPx.X).IsEqualApprox(
            (float)(320.0 / len * 11.0), 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Y).IsEqualApprox(
            (float)(26.0 / len * 11.0), 0.001f);

        // Fire jitter scale applies independently after jitter; direction
        // still includes the 6 px caster offset.
        s = State(ai1: 41f, ai2: 3f);
        s = Enemy.StepAi003FighterState(s, scrambler,
            Ctx(horizDist: 300f, targetCenterDist: 300f,
                fireScaleX: 50, fireScaleY: 50));
        double scaledLen = System.Math.Sqrt(150.0 * 150.0 + 3.0 * 3.0);
        AssertFloat(s.RangedShotVelocityPx.X).IsEqualApprox(
            (float)(150.0 / scaledLen * 11.0), 0.001f);
        AssertFloat(s.RangedShotVelocityPx.Y).IsEqualApprox(
            (float)(3.0 / scaledLen * 11.0), 0.001f);

        // Start aim vertical below/above picks direction codes 1 and 5.
        var below = Enemy.StepAi003FighterState(State(), scrambler,
            Ctx(horizDist: 0f, vertDelta: -300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(below.Ai2).IsEqual(1f);
        var above = Enemy.StepAi003FighterState(State(), scrambler,
            Ctx(horizDist: 0f, vertDelta: 300f, targetCenterDist: 300f,
                martianAttackLos: true));
        AssertFloat(above.Ai2).IsEqual(5f);

        // Beyond 700 px aim distance blocks start; still moves.
        var far = Enemy.StepAi003FighterState(State(), scrambler,
            Ctx(horizDist: 800f, targetCenterDist: 800f,
                martianAttackLos: true));
        AssertFloat(far.Ai1).IsEqual(0f);
        AssertFloat(far.Ai2).IsEqual(0f);
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);

        // justHit sets 30-tick cooldown and clears attack.
        var hit = Enemy.StepAi003FighterState(State(ai1: 50f, ai2: 3f),
            scrambler, Ctx(justHit: true, horizDist: 300f,
                targetCenterDist: 300f));
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertBool(hit.ShotTriggered).IsFalse();

        // Stuck counter is skipped while drawing (ai[2] > 0), then resumes.
        var drawing = Enemy.StepAi003FighterState(
            State(ai1: 50f, ai2: 3f, ai3: 5f), scrambler,
            Ctx(moved: false, horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(drawing.Ai3).IsEqual(5f);
        var idle = Enemy.StepAi003FighterState(
            State(ai1: 30f, ai2: 0f, ai3: 5f), scrambler,
            Ctx(moved: false, horizDist: 300f, targetCenterDist: 300f));
        AssertFloat(idle.Ai3).IsEqual(6f);

        // Close (<300 px) line of sight resets stuck and forces x0.8 drag.
        var close = Enemy.StepAi003FighterState(
            State(ai1: 30f, ai2: 0f, ai3: 7f,
                velocity: new Vector3(2f, 0f, 0f)), scrambler,
            Ctx(horizDist: 250f, targetCenterDist: 250f,
                martianCloseLos: true));
        AssertFloat(close.Ai3).IsEqual(0f);
        AssertFloat(close.VelocityPx.X).IsEqualApprox(1.6f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EngineerTurretTimerMovementAndCap()
    {
        var engineer = Enemy.ResolveAi003FighterProfile("MartianEngineer");

        // While ai[2] > 0 grounded horizontal motion drags x0.8 and timer +1.
        var busy = Enemy.StepAi003FighterState(
            State(ai2: 1f, velocity: new Vector3(1.4f, 0f, 0f)),
            engineer, Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(busy.VelocityPx.X).IsEqualApprox(1.12f, 0.001f);
        AssertFloat(busy.Ai2).IsEqual(2f);
        AssertBool(busy.EngineerTurretSpawnRequested).IsFalse();

        // ai[2] <= 0 accelerates 0.15 toward max 1.5.
        var idle = Enemy.StepAi003FighterState(State(), engineer,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(idle.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(idle.Ai2).IsEqual(1f);

        // ai[2] 29 -> 30 requests turret deployment.
        var deploy = Enemy.StepAi003FighterState(State(ai2: 29f), engineer,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(deploy.Ai2).IsEqual(30f);
        AssertBool(deploy.EngineerTurretSpawnRequested).IsTrue();

        // Turret cap checked immediately after increment before spawn tick.
        var capped = Enemy.StepAi003FighterState(State(ai2: 29f), engineer,
            Ctx(horizDist: 500f, targetCenterDist: 500f,
                engineerCapReached: true));
        AssertFloat(capped.Ai2).IsEqual(0f);
        AssertBool(capped.EngineerTurretSpawnRequested).IsFalse();

        // justHit overrides the timer to -30 and suppresses the 30 spawn.
        var hit = Enemy.StepAi003FighterState(State(ai2: 29f), engineer,
            Ctx(justHit: true, horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(hit.Ai2).IsEqual(-30f);
        AssertBool(hit.EngineerTurretSpawnRequested).IsFalse();

        // 59 -> 60 wraps to -120.
        var wrap = Enemy.StepAi003FighterState(State(ai2: 59f), engineer,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(wrap.Ai2).IsEqual(-120f);

        // Over-speed grounded drags x0.7 and skips acceleration.
        var fast = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2f, 0f, 0f)), engineer,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(1.4f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GigaZapperTimerCloseJumpAndScutlixMovement()
    {
        var giga = Enemy.ResolveAi003FighterProfile("GigaZapper");

        // Close-range 385/389 jump: along>=1, within 100x50 px, sets horiz
        // x2 capped at 3, upward 4 (then gravity 0.3 -> 3.7 Godot Y).
        var jump = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.5f, 0f, 0f)), giga,
            Ctx(horizDist: 50f, targetCenterDist: 50f));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);

        // Far away: no close jump.
        var far = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.5f, 0f, 0f)), giga,
            Ctx(horizDist: 150f, targetCenterDist: 150f));
        AssertBool(far.JumpedThisTick).IsFalse();

        // Giga timer 19 -> 20 fires 437, then door-ahead branch increments
        // the negative cooldown: roll 1 => -10 - 10 + 1 = -19.
        var shot = Enemy.StepAi003FighterState(State(ai2: 19f), giga,
            Ctx(horizDist: 500f, targetCenterDist: 500f,
                doorAhead: true, gigaRoll: 1));
        AssertBool(shot.GigaZapperShotTriggered).IsTrue();
        AssertFloat(shot.Ai2).IsEqual(-19f);

        // JustHit at 19 suppresses the shot and resets cooldown to -30 (+1).
        var hit = Enemy.StepAi003FighterState(State(ai2: 19f), giga,
            Ctx(justHit: true, horizDist: 500f, targetCenterDist: 500f,
                doorAhead: true, gigaRoll: 0));
        AssertBool(hit.GigaZapperShotTriggered).IsFalse();
        AssertFloat(hit.Ai2).IsEqual(-29f);

        // Scutlix custom branch speed 5, accel .25, drag .7.
        var scutlix = Enemy.ResolveAi003FighterProfile("MartianEnemy_391");
        var run = Enemy.StepAi003FighterState(State(), scutlix,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(run.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), scutlix,
            Ctx(horizDist: 500f, targetCenterDist: 500f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.2f, 0.001f);
    }
}
