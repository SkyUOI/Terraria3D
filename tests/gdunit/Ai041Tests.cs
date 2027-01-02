using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI041-HERPLING-DERPLING-BOMB: pure vanilla AI_041 state tests for
/// Herpling (174), Derpling (177) and Chattering Teeth Bomb (378).
/// </summary>
[TestSuite]
public partial class Ai041Tests
{
    private static Enemy.Ai041State Step(Enemy.Ai041State state, Vector3 toTargetPx,
        bool isDerpling = false, bool isChattering = false, bool wet = false,
        bool collideX = false, bool collideY = false,
        float oldVelocityYBeforeCollisionPx = 0f, bool stuckAtJumpOrigin = false,
        bool noseDustRoll = false) =>
        Enemy.StepAi041State(state, toTargetPx, isDerpling, isChattering, wet,
            collideX, collideY, oldVelocityYBeforeCollisionPx, stuckAtJumpOrigin,
            noseDustRoll);

    [TestCase]
    [RequireGodotRuntime]
    public void InitialResetGroundBonusAndActionWindup()
    {
        // Initial ai[2]==0 resets JumpTimer -100 and faces the target; Herpling gains
        // +5 and int(400/300*10)=13 on the ground -> -82.
        var herpling = Step(new Enemy.Ai041State(), new Vector3(300f, 0f, 0f));
        AssertInt(herpling.FacingSign).IsEqual(1);
        AssertFloat(herpling.Heading.X).IsEqual(1f);
        AssertFloat(herpling.JumpTimer).IsEqual(-82f);
        AssertFloat(herpling.Cooldown).IsEqual(1f);
        AssertFloat(herpling.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
        AssertBool(herpling.ClearJumpAnchorThisTick).IsTrue();
        AssertInt(herpling.Action).IsEqual(0);

        // Derpling gain +2 and int(400/300*5)=6 -> -92.
        var derpling = Step(new Enemy.Ai041State(), new Vector3(300f, 0f, 0f), isDerpling: true);
        AssertFloat(derpling.JumpTimer).IsEqual(-92f);

        // Chattering Teeth Bomb far from player (>64 px) runs the normal ground loop.
        var bomb = Step(new Enemy.Ai041State(), new Vector3(500f, 0f, 0f), isChattering: true);
        AssertInt(bomb.JumpCycle).IsEqual(0);
        AssertFloat(bomb.JumpTimer).IsEqual(-87f);
        AssertBool(bomb.Invulnerable).IsFalse();

        // Near jump threshold: ai[0] >= -30 sets aiAction=1 without jumping yet.
        var windup = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -34f,
        }, new Vector3(1000f, 0f, 0f));
        AssertFloat(windup.JumpTimer).IsEqual(-25f);
        AssertInt(windup.Action).IsEqual(1);
        AssertInt(windup.JumpCycle).IsEqual(0);

        var beforeWindup = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -40f,
        }, new Vector3(1000f, 0f, 0f));
        AssertFloat(beforeWindup.JumpTimer).IsEqual(-31f);
        AssertInt(beforeWindup.Action).IsEqual(0);

        // Ground damping: *0.8 and snap to zero below 0.1.
        var damped = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, new Vector3(1000f, 0f, 0f));
        AssertFloat(damped.VelocityPx.X).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(damped.JumpTimer).IsEqual(-91f);

        var snapped = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(0.05f, 0f, 0f),
        }, new Vector3(1000f, 0f, 0f));
        AssertFloat(snapped.VelocityPx.X).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JumpCyclesAndSpecialJumpAnchors()
    {
        // Herpling normal: velocity.Y=5-0.3 gravity; mid-range 300 px adds +1 -> X=6.
        var hNormal = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(hNormal.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);
        AssertFloat(hNormal.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(hNormal.JumpTimer).IsEqual(-120f);
        AssertInt(hNormal.JumpCycle).IsEqual(1);
        AssertBool(hNormal.StartedSpecialJump).IsFalse();

        // Herpling big hop when ai[1]==3: velocity.Y=9-0.3; X=(3+1)=4; ai[3] anchor set.
        var hBig = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
            JumpCycle = 3,
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(hBig.VelocityPx.Y).IsEqualApprox(8.7f, 0.0001f);
        AssertFloat(hBig.VelocityPx.X).IsEqualApprox(4f, 0.0001f);
        AssertFloat(hBig.JumpTimer).IsEqual(-200f);
        AssertInt(hBig.JumpCycle).IsEqual(0);
        AssertBool(hBig.StartedSpecialJump).IsTrue();

        // Outside 200..350 px no extra +1 horizontal push: X=5.
        var hFar = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
        }, new Vector3(500f, 0f, 0f));
        AssertFloat(hFar.VelocityPx.X).IsEqualApprox(5f, 0.0001f);
        AssertFloat(hFar.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);

        // Derpling normal hop after 2 normal hops: Y=7.5-0.3, X=(4+1)=5.
        var dNormal = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
        }, new Vector3(300f, 0f, 0f), isDerpling: true);
        AssertFloat(dNormal.VelocityPx.Y).IsEqualApprox(7.2f, 0.0001f);
        AssertFloat(dNormal.VelocityPx.X).IsEqualApprox(5f, 0.0001f);
        AssertFloat(dNormal.JumpTimer).IsEqual(-120f);
        AssertInt(dNormal.JumpCycle).IsEqual(1);

        // Derpling special hop when ai[1]==2: Y=11.5-0.3, X=(2+1)=3, anchor set.
        var dBig = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
            JumpCycle = 2,
        }, new Vector3(300f, 0f, 0f), isDerpling: true);
        AssertFloat(dBig.VelocityPx.Y).IsEqualApprox(11.2f, 0.0001f);
        AssertFloat(dBig.VelocityPx.X).IsEqualApprox(3f, 0.0001f);
        AssertFloat(dBig.JumpTimer).IsEqual(-200f);
        AssertInt(dBig.JumpCycle).IsEqual(0);
        AssertBool(dBig.StartedSpecialJump).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckOriginFlipCooldownAndInitialReset()
    {
        // Stuck at stored jump X flips heading, sets cooldown 300 and clears anchor.
        var stuck = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(300f, 0f, 0f), stuckAtJumpOrigin: true);
        AssertFloat(stuck.Heading.X).IsEqual(-1f);
        AssertInt(stuck.FacingSign).IsEqual(-1);
        AssertFloat(stuck.Cooldown).IsEqual(300f);
        AssertBool(stuck.ClearJumpAnchorThisTick).IsTrue();
        AssertFloat(stuck.JumpTimer).IsEqual(-82f);

        var next = Step(stuck, new Vector3(300f, 0f, 0f));
        AssertFloat(next.Cooldown).IsEqual(299f);
        AssertFloat(next.Heading.X).IsEqual(-1f);

        // Cooldown 0 resets JumpTimer/target even while airborne, then air steering runs.
        var reset = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 0f,
            JumpTimer = 123f,
            JumpCycle = 2,
            VelocityPx = new Vector3(0f, 2f, 0f),
        }, new Vector3(-100f, 0f, 0f));
        AssertFloat(reset.JumpTimer).IsEqual(-100f);
        AssertFloat(reset.Cooldown).IsEqual(1f);
        AssertFloat(reset.Heading.X).IsEqual(-1f);
        AssertInt(reset.FacingSign).IsEqual(-1);
        AssertFloat(reset.VelocityPx.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(reset.VelocityPx.Y).IsEqualApprox(1.7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AirSteeringAndDerplingCeilingBehavior()
    {
        // Herpling airborne rising: accelerates +0.2 along heading up to 3 px/tick.
        var rise = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(0f, 1f, 0f),
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(rise.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(rise.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);

        // Moving backwards slightly faster than 0.1 => damp *0.93 instead of accelerating.
        var backward = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(-1f, 1f, 0f),
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(backward.VelocityPx.X).IsEqualApprox(-0.93f, 0.0001f);

        // At max 3 px/tick no further acceleration.
        var maxed = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(3f, 1f, 0f),
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(maxed.VelocityPx.X).IsEqual(3f);

        // Derpling directly above the player: horizontal *0.92, rise *0.9 then -0.1, no steer.
        var above = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(1f, 2f, 0f),
        }, new Vector3(0f, -100f, 0f), isDerpling: true);
        AssertFloat(above.VelocityPx.X).IsEqualApprox(0.92f, 0.0001f);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(1.4f, 0.0001f);

        // Not horizontally overlapping => normal max-4 acceleration.
        var beside = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(1f, 2f, 0f),
        }, new Vector3(100f, -100f, 0f), isDerpling: true);
        AssertFloat(beside.VelocityPx.X).IsEqualApprox(1.2f, 0.0001f);
        AssertFloat(beside.VelocityPx.Y).IsEqualApprox(1.7f, 0.0001f);

        // Derpling max forward 4 => no steering change.
        var derpMax = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -120f,
            VelocityPx = new Vector3(4f, 1f, 0f),
        }, new Vector3(0f, 0f, 0f), isDerpling: true);
        AssertFloat(derpMax.VelocityPx.X).IsEqual(4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HerplingWetBounceAndDerplingWetImmunity()
    {
        // Grounded Herpling in water: +0.3 buoyancy -0.3 gravity = 0 vertical; air steering shifts X.
        var wetGround = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(300f, 0f, 0f), wet: true);
        AssertFloat(wetGround.VelocityPx.Y).IsEqual(0f);
        AssertFloat(wetGround.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(wetGround.JumpTimer).IsEqual(-100f);

        // Wet collideX sets literal direction=-1 (vanilla direction *= -direction);
        // airborne steer follows the new -X heading.
        var wetBounceX = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(0f, 1f, 0f),
        }, new Vector3(300f, 0f, 0f), wet: true, collideX: true);
        AssertFloat(wetBounceX.Heading.X).IsEqual(-1f);
        AssertInt(wetBounceX.FacingSign).IsEqual(-1);
        AssertFloat(wetBounceX.VelocityPx.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(wetBounceX.VelocityPx.Y).IsEqualApprox(1.0f, 0.0001f);

        // Already facing -1 also remains -1 (not reflected back to +1).
        var wetBounceNeg = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(-1f, 0f, 0f),
            FacingSign = -1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(0f, 1f, 0f),
        }, new Vector3(300f, 0f, 0f), wet: true, collideX: true);
        AssertFloat(wetBounceNeg.Heading.X).IsEqual(-1f);
        AssertInt(wetBounceNeg.FacingSign).IsEqual(-1);
        AssertFloat(wetBounceNeg.VelocityPx.X).IsEqualApprox(-0.2f, 0.0001f);

        // Wet collideY with previous falling velocity kicks +2 up: 2 + 0.3 - 0.3 = 2.
        var wetKickUp = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(300f, 0f, 0f), wet: true, collideY: true,
            oldVelocityYBeforeCollisionPx: -0.3f);
        AssertFloat(wetKickUp.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);
        AssertFloat(wetKickUp.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);

        // Wet collideY with previous rising velocity sets -5 down, then wet damping -> -4.75.
        var wetKickDown = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(300f, 0f, 0f), wet: true, collideY: true,
            oldVelocityYBeforeCollisionPx: 1f);
        AssertFloat(wetKickDown.VelocityPx.Y).IsEqualApprox(-4.75f, 0.0001f);

        // Derpling ignores water physics completely.
        var derpWet = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(300f, 0f, 0f), isDerpling: true, wet: true);
        AssertFloat(derpWet.JumpTimer).IsEqual(-92f);
        AssertFloat(derpWet.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
        AssertFloat(derpWet.VelocityPx.X).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChatteringTeethBombTriggerAnchoredCountdown()
    {
        // Within 64 px: arms at ai[1]=5, ai[2]=10 and returns before movement; gravity still applies.
        var armed = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, new Vector3(0f, 0f, 50f), isChattering: true);
        AssertInt(armed.JumpCycle).IsEqual(5);
        AssertFloat(armed.Cooldown).IsEqual(10f);
        AssertBool(armed.Invulnerable).IsFalse();
        AssertBool(armed.Finished).IsFalse();
        AssertFloat(armed.VelocityPx.X).IsEqual(1f);
        AssertFloat(armed.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        // Water arms the bomb even beyond 64 px.
        var wetArmed = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, new Vector3(500f, 0f, 0f), isChattering: true, wet: true);
        AssertInt(wetArmed.JumpCycle).IsEqual(5);
        AssertFloat(wetArmed.Cooldown).IsEqual(10f);

        // Dry beyond 64 px does not arm; normal hop windup continues.
        var farDry = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, new Vector3(500f, 0f, 0f), isChattering: true);
        AssertInt(farDry.JumpCycle).IsEqual(0);
        AssertFloat(farDry.Cooldown).IsEqual(1f);
        AssertFloat(farDry.JumpTimer).IsEqual(-87f);
        AssertFloat(farDry.VelocityPx.X).IsEqualApprox(0.8f, 0.0001f);

        // Countdown: step 1 -> ai[2] 9 invulnerable, steps 2..8 -> 2, step 9 -> finished at 1.
        var armedState = new Enemy.Ai041State
        {
            JumpCycle = 5,
            Cooldown = 10f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        };
        for (int i = 0; i < 8; i++)
        {
            armedState = Step(armedState, new Vector3(0f, 0f, 50f), isChattering: true);
            AssertBool(armedState.Invulnerable).IsTrue();
            AssertBool(armedState.Finished).IsFalse();
            AssertFloat(armedState.VelocityPx.X).IsEqual(0f);
        }
        AssertFloat(armedState.Cooldown).IsEqual(2f);
        armedState = Step(armedState, new Vector3(0f, 0f, 50f), isChattering: true);
        AssertFloat(armedState.Cooldown).IsEqual(1f);
        AssertBool(armedState.Finished).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChatteringNoseDustLeapAndBlastEffectFlags()
    {
        var far = new Vector3(500f, 0f, 0f);
        // Nose dust triggers only for type 378 when not armed and the 1/3 roll hits.
        var nose = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, far, isChattering: true, noseDustRoll: true);
        AssertBool(nose.NoseDustThisTick).IsTrue();
        var noNose = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = -100f,
        }, far, isChattering: true, noseDustRoll: false);
        AssertBool(noNose.NoseDustThisTick).IsFalse();

        // Armed ai[1]==5 never rolls nose dust; ai[2] 9 produces dust + Item14 sound.
        var armed = Step(new Enemy.Ai041State
        {
            JumpCycle = 5,
            Cooldown = 10f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, far, isChattering: true, noseDustRoll: true);
        AssertFloat(armed.Cooldown).IsEqual(9f);
        AssertBool(armed.NoseDustThisTick).IsFalse();
        AssertBool(armed.ExplosionDustThisTick).IsTrue();
        AssertBool(armed.PlayExplosionSound).IsTrue();

        // ai[2] 8 still has dust only; ai[2] 7 has none.
        var armed8 = Step(armed, far, isChattering: true);
        AssertFloat(armed8.Cooldown).IsEqual(8f);
        AssertBool(armed8.ExplosionDustThisTick).IsTrue();
        AssertBool(armed8.PlayExplosionSound).IsFalse();
        var armed7 = Step(armed8, far, isChattering: true);
        AssertFloat(armed7.Cooldown).IsEqual(7f);
        AssertBool(armed7.ExplosionDustThisTick).IsFalse();
        AssertBool(armed7.PlayExplosionSound).IsFalse();

        // Chattering jump trigger plays legacy (29,124); Herpling jump does not.
        var bombJump = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
        }, far, isChattering: true);
        AssertBool(bombJump.PlayLeapSound).IsTrue();
        var herplingJump = Step(new Enemy.Ai041State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Cooldown = 1f,
            JumpTimer = 0f,
        }, far);
        AssertBool(herplingJump.PlayLeapSound).IsFalse();
    }
}
