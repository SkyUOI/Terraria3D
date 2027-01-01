using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-PIRATE-RANGED: pure AI_003 ranged branch for Pirate Deadeye
/// 214, Crossbower 215 and Captain 216 (NPC.cs 9588-9624, 49828-50427).
/// </summary>
[TestSuite]
public partial class Ai003PirateRangedTests
{
    private static Enemy.Ai003FighterState State(float ai1 = 0f, float ai2 = 0f,
        float localAi2 = 0f, float localAi3 = 0f,
        Vector3? velocity = null) => new()
        {
            Ai0 = 0f,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = 0f,
            LocalAi2 = localAi2,
            LocalAi3 = localAi3,
            Heading = Vector3.Right,
            FacingSign = 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };

    private static Enemy.Ai003FighterContext Ctx(float horizDist = 100f,
        float verticalUpPx = 0f, bool los = true, bool hidden = false,
        int startJx = 0, int startJy = 0, int fireJx = 0, int fireJy = 0) => new()
        {
            TargetHeading = Vector3.Right,
            TargetValid = true,
            OnFloor = true,
            MovedHorizontally = true,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = verticalUpPx,
            TargetCenterDistancePx = Mathf.Sqrt(horizDist * horizDist +
                verticalUpPx * verticalUpPx),
            AttackLineOfSight = los,
            PirateTargetHidden = hidden,
            PirateStartJitterXPx = startJx,
            PirateStartJitterYScreenPx = startJy,
            PirateFireJitterXPx = fireJx,
            PirateFireJitterYScreenPx = fireJy,
            LifeFraction = 1f,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void PirateRangedProfilesMatchVanilla()
    {
        var deadeye = Enemy.ResolveAi003FighterProfile("PirateEnemy_214");
        AssertBool(deadeye.Valid).IsTrue();
        AssertFloat(deadeye.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(deadeye.AccelPx).IsEqual(0.09f);
        AssertFloat(deadeye.Drag).IsEqual(0.8f);
        AssertBool(deadeye.HasPirateRanged).IsTrue();
        AssertInt(deadeye.PirateRangedTypeId).IsEqual(214);
        AssertBool(deadeye.DoorPushAllowed).IsFalse();
        AssertBool(deadeye.DayDiscouragedImmune).IsFalse();
        AssertBool(deadeye.PirateInvasionDayExempt).IsTrue();
        AssertBool(deadeye.HasMartianBusyAction).IsTrue();
        AssertBool(deadeye.SkipStuckWhileAttacking).IsTrue();

        var crossbower = Enemy.ResolveAi003FighterProfile("PirateEnemy_215");
        AssertBool(crossbower.Valid).IsTrue();
        AssertFloat(crossbower.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(crossbower.AccelPx).IsEqual(0.08f);
        AssertFloat(crossbower.Drag).IsEqual(0.8f);
        AssertInt(crossbower.PirateRangedTypeId).IsEqual(215);
        AssertBool(crossbower.HasPirateRanged).IsTrue();

        var captain = Enemy.ResolveAi003FighterProfile("PirateEnemy_216");
        AssertBool(captain.Valid).IsTrue();
        AssertFloat(captain.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(captain.AccelPx).IsEqual(0.07f);
        AssertFloat(captain.Drag).IsEqual(0.8f);
        AssertInt(captain.PirateRangedTypeId).IsEqual(216);
        AssertBool(captain.HasPirateRanged).IsTrue();
        AssertBool(captain.DoorPushAllowed).IsFalse();

        // Melee crew profiles are not ranged.
        AssertBool(Enemy.ResolveAi003FighterProfile("PirateEnemy_212").HasPirateRanged).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("PirateEnemy_213").HasPirateRanged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PirateRangedStartAttackCyclesFireJitterAndOffsetsMatchVanilla()
    {
        var deadeye = Enemy.ResolveAi003FighterProfile("PirateEnemy_214");
        var crossbower = Enemy.ResolveAi003FighterProfile("PirateEnemy_215");
        var captain = Enemy.ResolveAi003FighterProfile("PirateEnemy_216");

        // Start attack 214: cycle 50, fireTimer 25, starts attack aim lead10%,
        // vertical screen -10 -> aim (100,-10) -> direction code 3, slows x.5.
        var start = Enemy.StepAi003FighterState(State(velocity: new Vector3(2f, 0f, 0f)),
            deadeye, Ctx(horizDist: 100f));
        AssertFloat(start.Ai1).IsEqual(50f);
        AssertFloat(start.Ai2).IsEqual(3f);
        AssertFloat(start.VelocityPx.X).IsEqual(1f);
        AssertInt(start.ShotTriggered ? 1 : 0).IsEqual(0);

        // Out of range 500 for 214: no start attack; 650/700 for 215/216.
        var far214 = Enemy.StepAi003FighterState(State(), deadeye, Ctx(horizDist: 600f));
        AssertFloat(far214.Ai1).IsEqual(0f);
        AssertFloat(far214.Ai2).IsEqual(0f);
        var far215 = Enemy.StepAi003FighterState(State(), crossbower, Ctx(horizDist: 600f));
        AssertFloat(far215.Ai1).IsEqual(90f);
        var far216 = Enemy.StepAi003FighterState(State(), captain,
            Ctx(horizDist: 600f));
        AssertFloat(far216.Ai1).IsEqual(9f);
        var tooFar216 = Enemy.StepAi003FighterState(State(), captain, Ctx(horizDist: 750f));
        AssertFloat(tooFar216.Ai1).IsEqual(0f);

        // Hidden/non-LOS target does not start attack (flag22 false).
        var hidden = Enemy.StepAi003FighterState(State(), deadeye,
            Ctx(hidden: true));
        AssertFloat(hidden.Ai1).IsEqual(0f);
        var noLos = Enemy.StepAi003FighterState(State(), deadeye, Ctx(los: false));
        AssertFloat(noLos.Ai1).IsEqual(0f);

        // 214 fire at ai1=25 (input 26 -> decrement 25): speed10, 214 spawn
        // offset 2.5x, Projectile 180 direction code 3, timer stays 25.
        var fire214 = Enemy.StepAi003FighterState(
            State(ai1: 26f, ai2: 1f), deadeye, Ctx(horizDist: 100f));
        AssertBool(fire214.ShotTriggered).IsTrue();
        AssertBool(fire214.PirateRangedHeavyShot).IsFalse();
        AssertFloat(fire214.RangedShotVelocityPx.X).IsEqualApprox(10f, 0.0001f);
        AssertFloat(fire214.RangedShotVelocityPx.Y).IsEqual(0f);
        AssertFloat(fire214.RangedShotOffsetPx.X).IsEqualApprox(25f, 0.0001f);
        AssertFloat(fire214.RangedShotOffsetPx.Y).IsEqual(0f);
        AssertFloat(fire214.Ai1).IsEqual(25f);
        AssertFloat(fire214.Ai2).IsEqual(3f);

        // 215 fire at ai1=45 with lead 8%: raw (100, -8), speed 14,
        // offset 1x velocity.
        var fire215 = Enemy.StepAi003FighterState(
            State(ai1: 46f, ai2: 1f), crossbower, Ctx(horizDist: 100f));
        float len215 = Mathf.Sqrt(100f * 100f + 8f * 8f);
        float expectedX215 = 14f * 100f / len215;
        float expectedY215 = 14f * 8f / len215;
        AssertBool(fire215.ShotTriggered).IsTrue();
        AssertFloat(fire215.RangedShotVelocityPx.X).IsEqualApprox(expectedX215, 0.0001f);
        AssertFloat(fire215.RangedShotVelocityPx.Y).IsEqualApprox(expectedY215, 0.0001f);
        AssertFloat(fire215.RangedShotOffsetPx.X).IsEqualApprox(expectedX215, 0.0001f);
        AssertFloat(fire215.RangedShotOffsetPx.Y).IsEqualApprox(expectedY215, 0.0001f);
        AssertFloat(fire215.Ai1).IsEqual(45f);

        // 216 normal cycle 9 fireTick 4: speed9, no lead, localAi2 increments.
        var fire216 = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 1f), captain, Ctx(horizDist: 100f));
        AssertBool(fire216.ShotTriggered).IsTrue();
        AssertBool(fire216.PirateRangedHeavyShot).IsFalse();
        AssertFloat(fire216.RangedShotVelocityPx.X).IsEqualApprox(9f, 0.0001f);
        AssertFloat(fire216.RangedShotVelocityPx.Y).IsEqual(0f);
        AssertFloat(fire216.RangedShotOffsetPx.X).IsEqualApprox(9f, 0.0001f);
        AssertFloat(fire216.LocalAi2).IsEqual(1f);
        AssertFloat(fire216.Ai1).IsEqual(4f);

        // 216 heavy cycle 180 fireTick90 (localAi2=20): speed15, lead10%,
        // raw (100,-10), heavy flag true, localAi2 21, timer 90.
        var fireHeavy = Enemy.StepAi003FighterState(
            State(ai1: 91f, ai2: 1f, localAi2: 20f), captain,
            Ctx(horizDist: 100f));
        float lenHeavy = Mathf.Sqrt(100f * 100f + 10f * 10f);
        AssertBool(fireHeavy.ShotTriggered).IsTrue();
        AssertBool(fireHeavy.PirateRangedHeavyShot).IsTrue();
        AssertFloat(fireHeavy.RangedShotVelocityPx.X).IsEqualApprox(
            15f * 100f / lenHeavy, 0.0001f);
        AssertFloat(fireHeavy.RangedShotVelocityPx.Y).IsEqualApprox(
            15f * 10f / lenHeavy, 0.0001f);
        AssertFloat(fireHeavy.LocalAi2).IsEqual(21f);
        AssertFloat(fireHeavy.Ai1).IsEqual(90f);

        // Heavy burst count LocalAi3=5: cycle max(60,180-100)=80 fireTick40.
        var fireBurst = Enemy.StepAi003FighterState(
            State(ai1: 41f, ai2: 1f, localAi2: 20f, localAi3: 5f), captain,
            Ctx(horizDist: 100f));
        AssertBool(fireBurst.ShotTriggered).IsTrue();
        AssertFloat(fireBurst.Ai1).IsEqual(40f);
        AssertBool(fireBurst.PirateRangedHeavyShot).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PirateRangedDrawDecayJustHitAndMovementMatchVanilla()
    {
        var deadeye = Enemy.ResolveAi003FighterProfile("PirateEnemy_214");
        var crossbower = Enemy.ResolveAi003FighterProfile("PirateEnemy_215");
        var captain = Enemy.ResolveAi003FighterProfile("PirateEnemy_216");

        // Drawing decay: ai1 decrements, velocity horizontal *0.9 each tick.
        var draw = Enemy.StepAi003FighterState(
            State(ai1: 10f, ai2: 1f, velocity: new Vector3(2f, 0f, 0f)),
            deadeye, Ctx(horizDist: 100f));
        AssertFloat(draw.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(draw.Ai1).IsEqual(9f);
        AssertFloat(draw.Ai2).IsEqual(1f);
        AssertBool(draw.ShotTriggered).IsFalse();

        // Drawing ending on ai1 0 resets ai2/ai1 then runs ai2<=0 movement:
        // 214 speed 2/.09: velocity 1 -> 1.09.
        var drawEnd = Enemy.StepAi003FighterState(
            State(ai1: 1f, ai2: 1f, velocity: new Vector3(1f, 0f, 0f)),
            deadeye, Ctx(horizDist: 1000f));
        AssertFloat(drawEnd.Ai2).IsEqual(0f);
        AssertFloat(drawEnd.Ai1).IsEqual(0f);
        AssertFloat(drawEnd.VelocityPx.X).IsEqualApprox(1.09f, 0.0001f);

        // justHit resets ai1=30, ai2=0 then ai2<=0 movement applies.
        var hitReal = Enemy.StepAi003FighterState(
            State(ai1: 10f, ai2: 2f), deadeye,
            Ctx(horizDist: 100f) with { JustHit = true });
        AssertFloat(hitReal.Ai1).IsEqual(30f);
        AssertFloat(hitReal.Ai2).IsEqual(0f);
        AssertFloat(hitReal.VelocityPx.X).IsEqualApprox(0.09f, 0.0001f);

        // Movement profiles when player is beyond max range (no start attack):
        // accel caps .09->2 / .08->1.5 / .07->1; over-speed grounded drag .8.
        var m214 = Enemy.StepAi003FighterState(State(), deadeye, Ctx(horizDist: 1000f));
        AssertFloat(m214.VelocityPx.X).IsEqualApprox(0.09f, 0.0001f);
        var m214Cap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.95f, 0f, 0f)), deadeye, Ctx(horizDist: 1000f));
        AssertFloat(m214Cap.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var m214Drag = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(3f, 0f, 0f)), deadeye, Ctx(horizDist: 1000f));
        AssertFloat(m214Drag.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);

        var m215 = Enemy.StepAi003FighterState(State(), crossbower, Ctx(horizDist: 1000f));
        AssertFloat(m215.VelocityPx.X).IsEqualApprox(0.08f, 0.0001f);
        var m215Cap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.45f, 0f, 0f)), crossbower, Ctx(horizDist: 1000f));
        AssertFloat(m215Cap.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);

        var m216 = Enemy.StepAi003FighterState(State(), captain, Ctx(horizDist: 1000f));
        AssertFloat(m216.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var m216Cap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.95f, 0f, 0f)), captain, Ctx(horizDist: 1000f));
        AssertFloat(m216Cap.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
    }
}
