using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-STARGAZER: pure tests for StardustStargazer 411
/// (NPC.cs 12662-12672, 48338-48380, 49828-50418, 50825-50854,
/// 59318-59351, 66132, 69872) and Projectile 537 AI_084
/// (Projectile.cs 5427-5436, 10869, 13913-13923, 26938-27245,
/// 28099-28129).
/// </summary>
[TestSuite]
public partial class Ai003StargazerTests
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
        bool targetValid = false, bool onFloor = true, bool moved = true,
        bool justHit = false, bool dayAboveSurface = false,
        bool attackLos = false, bool hidden = false,
        float horizontalDistance = 0f, float verticalDelta = 0f,
        Vector3? toTarget = null, Vector3? targetHeading = null,
        Vector2? jitter = null,
        bool aheadHeadBlocked = false, bool aheadTorsoBlocked = false,
        bool aheadFootSolid = false, bool stepUpPossible = false,
        bool ledgeAheadNoFloor = false,
        bool targetAtOrAboveBottom = true, bool expertMode = false,
        bool expertJump = false, bool discouraged = false,
        bool aheadAboveHeadBlocked = false)
    {
        Vector3 target = toTarget ??
            new Vector3(horizontalDistance, verticalDelta, 0f);
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = false,
            AheadFootSolid = aheadFootSolid,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            AheadAboveHeadBlocked = aheadAboveHeadBlocked,
            StepUpPossible = stepUpPossible,
            LedgeAheadNoFloor = ledgeAheadNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistance,
            VerticalCenterDeltaPx = verticalDelta,
            TargetCenterDistancePx = target.Length(),
            ExpertMode = expertMode,
            LifeFraction = 1f,
            AttackLineOfSight = attackLos,
            ToTargetCenterPx = target,
            TargetVelocityPx = Vector3.Zero,
            StargazerAimJitterPx = jitter ?? Vector2.Zero,
            StargazerTargetHidden = hidden,
        };
    }

    private static Enemy.Ai003FighterState StepS(
        Enemy.Ai003FighterState state, Enemy.Ai003FighterContext ctx,
        bool justHit = false) =>
        LunarEnemy.StepLunarAi003StargazerTick(state, in ctx, justHit);

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileFlagsMovementAndDayWindow()
    {
        foreach (string id in new[]
                 {
                     "StardustStargazer", "Stargazer", "StardustSoldier",
                     "LunarEnemy_411",
                 })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(2f);
            AssertFloat(alias.AccelPx).IsEqual(0.5f);
            AssertFloat(alias.Drag).IsEqual(0.8f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
            AssertBool(alias.HasStardustStargazer).IsTrue();
            AssertBool(alias.SkipStuckWhileAttacking).IsTrue();
            AssertBool(alias.SkipStuckCounter).IsFalse();
            AssertBool(alias.HasMartianBusyAction).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        AssertInt(LunarEnemy.LunarAi003StargazerNpcId).IsEqual(411);
        AssertInt(LunarEnemy.LunarAi003StargazerProjectileId).IsEqual(537);
        AssertFloat(LunarEnemy.LunarAi003StargazerBaseKnockbackResist)
            .IsEqual(0.4f);
        AssertInt(LunarEnemy.ResolveLunarAi003StargazerShotDamage("Classic"))
            .IsEqual(60);
        AssertInt(LunarEnemy.ResolveLunarAi003StargazerShotDamage("Expert"))
            .IsEqual(90);
        AssertInt(LunarEnemy.ResolveLunarAi003StargazerShotDamage("Master"))
            .IsEqual(135);
        AssertInt(LunarEnemy.ResolveLunarAi003StargazerShotDamage("Journey"))
            .IsEqual(30);

        var profile = Enemy.ResolveAi003FighterProfile("StardustStargazer");

        // Movement 2/.5/.8 runs inside the ranged block when ai2<=0.
        var speed = Enemy.StepAi003FighterState(State(), profile, Ctx());
        AssertFloat(speed.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var maxSpeed = State();
        for (int i = 0; i < 10; i++)
            maxSpeed = Enemy.StepAi003FighterState(maxSpeed, profile, Ctx());
        AssertFloat(maxSpeed.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var overGround = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2.5f, 0f, 0f)), profile, Ctx());
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var overAir = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2.5f, 1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAir.VelocityPx.X).IsEqualApprox(2.5f, 0.0001f);
        AssertFloat(overAir.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
        var reverse = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left,
                velocity: new Vector3(-1f, 0f, 0f)), profile,
            Ctx(targetHeading: Vector3.Left));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-1.5f, 0.0001f);

        // Default gravity .3 / maxFall 10 for type 411.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var maxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(maxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Stuck counter runs while ai2==0, skipped while ai2>0
        // (flag10 disabled), and justHit resets ai3 to 0.
        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var busy = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai1: 100f, ai2: 3f, ai3: 5f),
            profile, Ctx(moved: false));
        AssertFloat(busy.Ai3).IsEqual(5f);
        AssertFloat(busy.Ai1).IsEqual(99f);
        AssertFloat(busy.Ai2).IsEqual(3f);
        AssertFloat(busy.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        var justHit = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai3: 5f), profile,
            Ctx(moved: false, justHit: true));
        AssertFloat(justHit.Ai3).IsEqual(0f);
        AssertFloat(justHit.Ai1).IsEqual(30f);
        AssertFloat(justHit.Ai2).IsEqual(0f);

        // Busy action (NPC.cs 50854) prevents idle flip / EncourageDespawn
        // while ai2>0 even when not in the targeting branch.
        var busyIdle = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai1: 100f, ai2: 3f, ai3: 60f),
            profile,
            Ctx(moved: false, dayAboveSurface: true,
                discouraged: true));
        AssertBool(busyIdle.DespawnEncouraged).IsFalse();
        AssertFloat(busyIdle.Ai0).IsEqual(0f);
        AssertFloat(busyIdle.Ai1).IsEqual(99f);
        var idle = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai3: 60f), profile,
            Ctx(moved: false, dayAboveSurface: true,
                discouraged: true));
        AssertBool(idle.DespawnEncouraged).IsTrue();
        AssertFloat(idle.Ai0).IsEqual(1f);

        // Day-discouraged only during 90<=ai1<180 (NPC.cs 50825).
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, false, false, 89f)).IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, false, false, 90f)).IsTrue();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, false, false, 179f)).IsTrue();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, false, false, 180f)).IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, true, false, 120f)).IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            true, false, true, 120f)).IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003StargazerDayDiscouraged(
            false, false, false, 120f)).IsFalse();

        // SpriteDirection=-direction in the firing window means wall/step
        // jumps only when moving opposite direction (along<0).
        var forwardWindow = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 150f, ai2: 3f),
            profile,
            Ctx(onFloor: true, aheadTorsoBlocked: true,
                aheadAboveHeadBlocked: false));
        AssertFloat(forwardWindow.VelocityPx.Y).IsEqual(0f);
        var backwardWindow = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-1f, 0f, 0f), ai1: 150f, ai2: 3f),
            profile,
            Ctx(onFloor: true, aheadTorsoBlocked: true,
                aheadAboveHeadBlocked: false));
        AssertFloat(backwardWindow.VelocityPx.Y)
            .IsEqualApprox(5.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RangedCycleFireAimCleanupMovementAndTriggerGate()
    {
        // Trigger: grounded, visible, line of sight, aim length <700 px,
        // horizontal velocity x0.5, ai1=330, ai2 direction code 3.
        var triggered = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 0f, ai2: 0f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(triggered.Ai1).IsEqual(330f);
        AssertFloat(triggered.Ai2).IsEqual(3f);
        // Trigger halves x, then movement runs same tick because ai1=330 is
        // outside [120,240): .5 + accel .5 = 1.0.
        AssertFloat(triggered.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertBool(triggered.StargazerShotTriggered).IsFalse();

        // Hidden target or no LOS or out of range prevents the trigger.
        var hidden = StepS(State(),
            Ctx(targetValid: true, attackLos: true, hidden: true,
                toTarget: new Vector3(300f, 0f, 0f)));
        AssertFloat(hidden.Ai1).IsEqual(0f);
        AssertFloat(hidden.Ai2).IsEqual(0f);
        var noLos = StepS(State(),
            Ctx(targetValid: true, attackLos: false,
                toTarget: new Vector3(300f, 0f, 0f)));
        AssertFloat(noLos.Ai1).IsEqual(0f);
        var far = StepS(State(),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(700f, 0f, 0f)));
        AssertFloat(far.Ai1).IsEqual(0f);
        AssertFloat(far.Ai2).IsEqual(0f);

        // ai1 decrements every tick; justHit sets ai1=30/ai2=0.
        var decrement = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 300f, ai2: 3f),
            Ctx(targetValid: false), justHit: false);
        AssertFloat(decrement.Ai1).IsEqual(299f);
        AssertFloat(decrement.Ai2).IsEqual(3f);
        var hit = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 200f, ai2: 3f),
            Ctx(targetValid: false), justHit: true);
        AssertFloat(hit.Ai1).IsEqual(30f);
        AssertFloat(hit.Ai2).IsEqual(0f);
        AssertBool(hit.StargazerShotTriggered).IsFalse();

        // flag19 captured before decrement: fires at ai1==220 only when the
        // tick started at >220; target heading update happens on that tick.
        var firing = StepS(
            State(heading: Vector3.Right,
                velocity: new Vector3(1f, 0f, 0f), ai1: 221f, ai2: 3f),
            Ctx(targetValid: true,
                targetHeading: Vector3.Left,
                toTarget: new Vector3(-300f, 100f, 0f),
                horizontalDistance: 300f, verticalDelta: 100f));
        AssertBool(firing.StargazerShotTriggered).IsTrue();
        AssertFloat(firing.Ai1).IsEqual(220f);
        AssertFloat(firing.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertFloat(firing.Ai2).IsEqual(3f);
        AssertFloat(firing.StargazerShotVelocityPx.Length())
            .IsEqualApprox(1f, 0.0001f);
        AssertFloat(firing.StargazerShotVelocityPx.X).IsLess(0f);
        AssertFloat(firing.StargazerShotVelocityPx.Y).IsGreater(0f);
        AssertFloat(firing.StargazerShotOriginOffsetPx.Length())
            .IsEqual(0f);

        // Starting at 220 (not >220) -> flag19=false -> decrements to 219
        // and does not fire even when ai1 would pass through 220 later.
        var noFireAt220 = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 220f, ai2: 3f),
            Ctx(targetValid: true, targetHeading: Vector3.Left,
                toTarget: new Vector3(-300f, 0f, 0f)));
        AssertBool(noFireAt220.StargazerShotTriggered).IsFalse();
        AssertFloat(noFireAt220.Ai1).IsEqual(219f);
        AssertFloat(noFireAt220.Heading.X).IsEqual(1f);
        var later = StepS(noFireAt220,
            Ctx(targetValid: true, toTarget: new Vector3(300f, 0f, 0f)));
        AssertBool(later.StargazerShotTriggered).IsFalse();
        AssertFloat(later.Ai1).IsEqual(218f);

        // Full trigger-to-fire cycle takes 110 ticks after the trigger tick.
        var cycle = StepS(State(),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(300f, 0f, 0f)));
        AssertFloat(cycle.Ai1).IsEqual(330f);
        int fireTick = -1;
        for (int i = 1; i <= 115; i++)
        {
            cycle = StepS(cycle,
                Ctx(targetValid: true, attackLos: true,
                    toTarget: new Vector3(300f, 0f, 0f)));
            if (cycle.StargazerShotTriggered)
            {
                fireTick = i;
                break;
            }
        }
        AssertInt(fireTick).IsEqual(110);
        AssertFloat(cycle.Ai1).IsEqual(220f);

        // Active attack grounded window [120,240): x0.9 decay and movement
        // skipped while ai2>0 inside the window.
        var window = StepS(
            State(velocity: new Vector3(2f, 0f, 0f), ai1: 240f, ai2: 3f),
            Ctx());
        AssertFloat(window.Ai1).IsEqual(239f);
        AssertFloat(window.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);
        var outsideWindowHigh = StepS(
            State(velocity: new Vector3(2f, 0f, 0f), ai1: 241f, ai2: 3f),
            Ctx());
        AssertFloat(outsideWindowHigh.Ai1).IsEqual(240f);
        AssertFloat(outsideWindowHigh.VelocityPx.X)
            .IsEqualApprox(2f, 0.0001f);
        var outsideWindowLow = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 120f, ai2: 3f),
            Ctx());
        AssertFloat(outsideWindowLow.Ai1).IsEqual(119f);
        AssertFloat(outsideWindowLow.VelocityPx.X)
            .IsEqualApprox(1.5f, 0.0001f);
        // At ai1=121 -> decrements to 120 (still in window): decay only.
        var windowStart = StepS(
            State(velocity: new Vector3(2f, 0f, 0f), ai1: 121f, ai2: 3f),
            Ctx());
        AssertFloat(windowStart.Ai1).IsEqual(120f);
        AssertFloat(windowStart.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);

        // Airborne attack cleanup resets ai2/ai1, no x0.9 decay, then
        // movement branch runs because ai2<=0.
        var airCancel = StepS(
            State(velocity: new Vector3(0.5f, 1f, 0f), ai1: 200f, ai2: 3f),
            Ctx(onFloor: false));
        AssertFloat(airCancel.Ai1).IsEqual(0f);
        AssertFloat(airCancel.Ai2).IsEqual(0f);
        AssertFloat(airCancel.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(airCancel.VelocityPx.Y).IsEqualApprox(1f, 0.0001f);

        // Airborne velocity also cancels an active attack already in the
        // window (the cleanup condition comes before the decay branch).
        var airWindowCancel = StepS(
            State(velocity: new Vector3(2f, 1f, 0f), ai1: 200f, ai2: 3f),
            Ctx(onFloor: false));
        AssertFloat(airWindowCancel.Ai1).IsEqual(0f);
        AssertFloat(airWindowCancel.Ai2).IsEqual(0f);
        AssertFloat(airWindowCancel.VelocityPx.X)
            .IsEqualApprox(2f, 0.0001f);

        // ai1<=0 cleanup; trigger can start a fresh attack on the same tick
        // when the target is valid/visible/in range/LOS.
        var timeoutRetrigger = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: true, attackLos: true,
                toTarget: new Vector3(100f, 0f, 0f)));
        AssertFloat(timeoutRetrigger.Ai1).IsEqual(330f);
        AssertFloat(timeoutRetrigger.Ai2).IsEqual(3f);
        AssertFloat(timeoutRetrigger.VelocityPx.X)
            .IsEqualApprox(1f, 0.0001f);
        var timeout = StepS(
            State(velocity: new Vector3(1f, 0f, 0f), ai1: 1f, ai2: 3f),
            Ctx(targetValid: false));
        AssertFloat(timeout.Ai1).IsEqual(0f);
        AssertFloat(timeout.Ai2).IsEqual(0f);

        // Aim with zero jitter and target above: vertical lead is 10% of
        // horizontal distance; direction code 2 for diagonal down / 4 up.
        var upShot = StepS(
            State(ai1: 221f, ai2: 3f),
            Ctx(targetValid: true, toTarget: new Vector3(100f, 200f, 0f),
                horizontalDistance: 100f, verticalDelta: 200f));
        AssertBool(upShot.StargazerShotTriggered).IsTrue();
        AssertFloat(upShot.Ai2).IsEqual(5f);
        AssertFloat(upShot.StargazerShotVelocityPx.Y).IsGreater(0f);
        AssertFloat(upShot.StargazerShotVelocityPx.X).IsGreater(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile537StateScaleBeamAndCollisionMath()
    {
        AssertBool(BossHazardProjectile.IsFiniteProjectile537Vector(
            new Vector3(1f, 2f, 3f))).IsTrue();
        AssertBool(BossHazardProjectile.IsFiniteProjectile537Vector(
            new Vector3(float.NaN, 0f, 0f))).IsFalse();
        AssertFloat(BossHazardProjectile.NormalizeProjectile537Direction(
            Vector3.Zero).Y).IsEqual(1f);
        AssertFloat(BossHazardProjectile.NormalizeProjectile537Direction(
            new Vector3(3f, 4f, 0f)).Length()).IsEqualApprox(1f, 0.0001f);

        AssertFloat(BossHazardProjectile.Projectile537ScaleAtTick(0f))
            .IsEqual(0f);
        AssertFloat(BossHazardProjectile.Projectile537ScaleAtTick(1f))
            .IsEqualApprox(Mathf.Sin(Mathf.Pi / 90f) * 8f, 0.0001f);
        AssertFloat(BossHazardProjectile.Projectile537ScaleAtTick(45f))
            .IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(BossHazardProjectile.Projectile537ScaleAtTick(89f))
            .IsEqualApprox(Mathf.Sin(89f * Mathf.Pi / 90f) * 8f, 0.0001f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(20f))
            .IsEqual(0f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(25f))
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(30f))
            .IsEqual(1f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(60f))
            .IsEqual(1f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(75f))
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(BossHazardProjectile.Projectile537VisualFadeAtTick(90f))
            .IsEqual(0f);
        AssertFloat(BossHazardProjectile.Projectile537VisualWidthScaleAtFade(
            0f)).IsEqual(0.25f);
        AssertFloat(BossHazardProjectile.Projectile537VisualWidthScaleAtFade(
            1f)).IsEqual(1.5f);

        // Attach: owner center + direction*6 px + 4 px up (screen -4).
        Vector3 attach = BossHazardProjectile.Projectile537AttachPosition(
            new Vector3(10f, 5f, 2f), Vector3.Right, 0.03125f);
        AssertFloat(attach.X).IsEqualApprox(10f + 6f * 0.03125f, 0.0001f);
        AssertFloat(attach.Y).IsEqualApprox(5f + 4f * 0.03125f, 0.0001f);
        AssertFloat(attach.Z).IsEqualApprox(2f, 0.0001f);
        Vector3 attachLeft =
            BossHazardProjectile.Projectile537AttachPosition(
                Vector3.Zero, Vector3.Left, 0.03125f);
        AssertFloat(attachLeft.X).IsEqualApprox(-6f * 0.03125f, 0.0001f);
        AssertFloat(attachLeft.Y).IsEqualApprox(4f * 0.03125f, 0.0001f);

        // Lifecycle: missing owner kills before increment.
        var noOwner = BossHazardProjectile.StepProjectile537State(
            new BossHazardProjectile.Projectile537State
            {
                Direction = Vector3.Right,
            },
            new BossHazardProjectile.Projectile537Context
            {
                OwnerValid = false,
                ScanDistancePx = 2400f,
            });
        AssertBool(noOwner.Dead).IsTrue();
        AssertFloat(noOwner.LocalAi0).IsEqual(0f);

        var state = new BossHazardProjectile.Projectile537State
        {
            Direction = Vector3.Right,
        };
        var ctx = new BossHazardProjectile.Projectile537Context
        {
            OwnerValid = true,
            ScanDistancePx = 2400f,
        };
        state = BossHazardProjectile.StepProjectile537State(state, in ctx);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.LocalAi1).IsEqualApprox(1200f, 0.001f);
        AssertFloat(state.Scale).IsEqualApprox(
            Mathf.Sin(Mathf.Pi / 90f) * 8f, 0.0001f);
        AssertBool(state.CanDamage).IsFalse();
        AssertFloat(state.VisualFade).IsEqual(0f);
        AssertFloat(state.VisualWidthScale).IsEqual(0.25f);
        state = BossHazardProjectile.StepProjectile537State(state, in ctx);
        AssertFloat(state.LocalAi1).IsEqualApprox(1800f, 0.001f);

        for (int i = 3; i <= 30; i++)
            state = BossHazardProjectile.StepProjectile537State(
                state, in ctx);
        AssertFloat(state.LocalAi0).IsEqual(30f);
        AssertBool(state.CanDamage).IsFalse();
        AssertFloat(state.VisualFade).IsEqual(1f);
        AssertFloat(state.VisualWidthScale).IsEqual(1.5f);
        state = BossHazardProjectile.StepProjectile537State(state, in ctx);
        AssertFloat(state.LocalAi0).IsEqual(31f);
        AssertBool(state.CanDamage).IsTrue();
        for (int i = 32; i <= 89; i++)
            state = BossHazardProjectile.StepProjectile537State(
                state, in ctx);
        AssertFloat(state.LocalAi0).IsEqual(89f);
        AssertBool(state.Dead).IsFalse();
        state = BossHazardProjectile.StepProjectile537State(state, in ctx);
        AssertFloat(state.LocalAi0).IsEqual(90f);
        AssertBool(state.Dead).IsTrue();
        AssertBool(state.CanDamage).IsFalse();

        // Terrain scan shortening: Lerp 50% to new scan each tick.
        var scanState = new BossHazardProjectile.Projectile537State
        {
            Direction = Vector3.Up,
            LocalAi1 = 100f,
        };
        var shortScan = new BossHazardProjectile.Projectile537Context
        {
            OwnerValid = true,
            ScanDistancePx = 200f,
        };
        scanState = BossHazardProjectile.StepProjectile537State(
            scanState, in shortScan);
        AssertFloat(scanState.LocalAi1).IsEqualApprox(150f, 0.001f);
        AssertFloat(scanState.Direction.Y).IsEqual(1f);

        // Beam collision: pierce line width 22*scale px around segment
        // from center to center+direction*localAI1, against a vertical
        // player capsule axis.
        const float pixel = 0.03125f;
        const float scale = 0.8f;
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 200f, scale, pixel,
            new Vector3(3f, 0f, 0f), 0.725f, 0.45f)).IsTrue();
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 200f, scale, pixel,
            new Vector3(3f, 1f, 0f), 0.725f, 0.45f)).IsTrue();
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 200f, scale, pixel,
            new Vector3(3f, 2f, 0f), 0.725f, 0.45f)).IsFalse();
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 200f, scale, pixel,
            new Vector3(3f, 0f, 1f), 0.725f, 0.45f)).IsFalse();
        // Beyond beam end (localAI1=100 -> 3.125 world).
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 100f, scale, pixel,
            new Vector3(5f, 0f, 0f), 0.725f, 0.45f)).IsFalse();
        // Zero beam length or zero scale never hits.
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 0f, scale, pixel,
            Vector3.Zero, 0.725f, 0.45f)).IsFalse();
        AssertBool(BossHazardProjectile.Projectile537BeamHitsPlayer(
            Vector3.Zero, Vector3.Right, 200f, 0f, pixel,
            Vector3.Zero, 0.725f, 0.45f)).IsFalse();
    }
}
