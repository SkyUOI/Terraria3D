using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI022-GASTROPOD-ICE-ICHOR: pure AI_022 caster branches for Gastropod
/// (122), Ice Elemental (169) and Ichor Sticker (268).
/// </summary>
[TestSuite]
public partial class Ai022SpellTests
{
    private static Enemy.Ai022State Step(Enemy.Ai022State state, Vector3 toTargetPx,
        Enemy.Ai022Kind kind, bool gone = false, bool solidAhead = false,
        bool immediateSolid = false, bool overheadSolid = false,
        bool justHit = false, bool canHitTarget = true, bool firingRange = true,
        int ichorRoll = 0) =>
        Enemy.StepAi022State(state, toTargetPx, Vector3.Zero, kind, false, false,
            false, false, Vector3.Zero, solidAhead, immediateSolid, 0, gone,
            justHit, canHitTarget, firingRange, overheadSolid, ichorRoll);

    [TestCase]
    [RequireGodotRuntime]
    public void GastropodChargeFireCooldownAndJustHit()
    {
        // localAI[1] 120 -> 121 > 120 resets and starts ai[3]=1 when in range/LoS.
        var charge = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            Ai3 = 0f,
            LocalAi1 = 120f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.Gastropod);
        AssertFloat(charge.Ai3).IsEqual(1f);
        AssertFloat(charge.LocalAi1).IsEqual(0f);
        AssertBool(charge.FireProjectileThisTick).IsFalse();
        AssertFloat(charge.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(charge.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);

        // No line of sight resets the charge but does not start the cast cycle.
        var blocked = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 0f,
            LocalAi1 = 120f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.Gastropod, canHitTarget: false);
        AssertFloat(blocked.Ai3).IsEqual(0f);
        AssertFloat(blocked.LocalAi1).IsEqual(0f);

        // ai[3]==32 fires projectile 84 then advances to 33.
        var fire = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 32f,
            LocalAi1 = 0f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.Gastropod);
        AssertBool(fire.FireProjectileThisTick).IsTrue();
        AssertFloat(fire.Ai3).IsEqual(33f);

        // ai[3] 63 -> 64 wraps to 0 and starts counting localAI[1] again.
        var wrap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 63f,
            LocalAi1 = 0f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.Gastropod,
            canHitTarget: false, firingRange: false);
        AssertFloat(wrap.Ai3).IsEqual(0f);
        AssertFloat(wrap.LocalAi1).IsEqual(1f);
        AssertBool(wrap.FireProjectileThisTick).IsFalse();

        // justHit resets ai[3]/localAI[1], then the ai[3]==0 branch increments localAI[1] to 1.
        var hit = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 20f,
            LocalAi1 = 50f,
            Cycle = 12f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.Gastropod, justHit: true);
        AssertFloat(hit.Ai3).IsEqual(0f);
        AssertFloat(hit.LocalAi1).IsEqual(1f);
        AssertFloat(hit.Cycle).IsEqual(1f); // justHit resets Cycle to 0 then anchor branch adds 1
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IceElementalChargeFireAimAndOverheadScan()
    {
        // Charge 120 -> start ai[3]=1; Ice Elemental fall uses -0.2 (Pixie group).
        var charge = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            DirectionY = 1,
            Ai3 = 0f,
            LocalAi1 = 120f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IceElemental);
        AssertFloat(charge.Ai3).IsEqual(1f);
        AssertFloat(charge.LocalAi1).IsEqual(0f);
        AssertFloat(charge.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(charge.VelocityPx.Y).IsEqualApprox(-0.24f, 0.0001f);
        AssertInt(charge.FacingSign).IsEqual(1);

        // ai[3]==16 fires projectile 128 and advances to 17.
        var fire = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 16f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IceElemental);
        AssertBool(fire.FireProjectileThisTick).IsTrue();
        AssertFloat(fire.Ai3).IsEqual(17f);

        // Left-facing target flips direction and tracks rotation.
        var left = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 0f,
        }, new Vector3(-100f, 50f, 0f), Enemy.Ai022Kind.IceElemental, solidAhead: true);
        AssertInt(left.FacingSign).IsEqual(-1);
        AssertFloat(left.Heading.X).IsEqual(-1f);
        AssertFloat(Mathf.Abs(left.Rotation)).IsGreater(0f);

        // Overhead obstacle sets flag30 -> no ground lift, forced fall -0.2 + steer.
        var overhead = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 20f,
        }, new Vector3(100f, 50f, 0f), Enemy.Ai022Kind.IceElemental,
            solidAhead: true, overheadSolid: true);
        AssertBool(overhead.Flag30).IsTrue();
        AssertBool(overhead.NoSolidAhead).IsTrue();
        AssertBool(overhead.ImmediateSolidAhead).IsFalse();
        AssertFloat(overhead.VelocityPx.Y).IsEqualApprox(-0.19f, 0.0001f);

        // With ground and immediate obstacle, Ice Elemental lifts +0.2 before steering.
        var lift = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 20f,
            VelocityPx = new Vector3(0f, -1f, 0f),
        }, new Vector3(100f, 50f, 0f), Enemy.Ai022Kind.IceElemental,
            solidAhead: true, immediateSolid: true);
        AssertFloat(lift.VelocityPx.Y).IsEqualApprox(-0.79f, 0.0001f);

        // Wet lift is Pixie-only: Ice Elemental does not get the +0.2 water boost.
        var wet = Enemy.StepAi022State(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 20f,
        }, Vector3.Right * 100f, Vector3.Zero, Enemy.Ai022Kind.IceElemental,
            false, true, false, false, Vector3.Zero, true, false, 0, false);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-0.04f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IchorStickerTimerJustHitRotationOverheadAndRange()
    {
        // ai[3] 59 -> 60 reaches 60+roll(0) and fires projectile 288; resets ai[3]=0.
        var fire = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 59f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            canHitTarget: true, firingRange: true, ichorRoll: 0);
        AssertBool(fire.FireProjectileThisTick).IsTrue();
        AssertFloat(fire.Ai3).IsEqual(0f);

        // Max roll 59 => threshold 119, so 60 does not trigger.
        var noFire = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 59f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            canHitTarget: true, firingRange: true, ichorRoll: 59);
        AssertBool(noFire.FireProjectileThisTick).IsFalse();
        AssertFloat(noFire.Ai3).IsEqual(60f);

        // Threshold met but outside range/LoS still resets ai[3] without firing.
        var outOfRange = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 59f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            canHitTarget: true, firingRange: false, ichorRoll: 0);
        AssertBool(outOfRange.FireProjectileThisTick).IsFalse();
        AssertFloat(outOfRange.Ai3).IsEqual(0f);

        // justHit increments then forces ai[3] = -45 and clears localAI[1].
        var hit = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 10f,
            LocalAi1 = 12f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker, justHit: true);
        AssertFloat(hit.Ai3).IsEqual(-45f);
        AssertFloat(hit.LocalAi1).IsEqual(0f);
        var next = Step(hit, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker);
        AssertFloat(next.Ai3).IsEqual(-44f);

        // Rotation uses velocity.X * 0.1.
        var rotated = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 10f,
            VelocityPx = new Vector3(3f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            solidAhead: true, ichorRoll: 59);
        AssertFloat(rotated.Rotation).IsEqualApprox(0.3f, 0.0001f);

        // Overhead obstacle sets flag30 and adds downward 2 px/tick before fall -0.1.
        var overhead = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 10f,
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            solidAhead: true, overheadSolid: true, ichorRoll: 59);
        AssertBool(overhead.Flag30).IsTrue();
        AssertBool(overhead.NoSolidAhead).IsTrue();
        AssertFloat(overhead.VelocityPx.Y).IsEqualApprox(-2.1f, 0.0001f);

        // Default horizontal max 2 (same as Floaty Gross/Ghost).
        var cap = Step(new Enemy.Ai022State
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Ai3 = 10f,
            VelocityPx = new Vector3(1.95f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f), Enemy.Ai022Kind.IchorSticker,
            solidAhead: true, ichorRoll: 59);
        AssertFloat(cap.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
    }
}
