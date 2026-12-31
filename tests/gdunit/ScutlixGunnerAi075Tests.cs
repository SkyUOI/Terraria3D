using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI075-SCUTLIX-GUNNER: pure vanilla AI_075 rider timer/aim/fire logic
/// for Martian Scutlix Gunner 390.
/// </summary>
[TestSuite]
public partial class ScutlixGunnerAi075Tests
{
    private static MartianEnemy.Ai075Context Ctx(
        Vector3 toTargetPx, bool facingMatches = true,
        Vector3? facingAxis = null, bool canHit = true,
        bool targetValid = true, bool justHit = false,
        int jitterX = 0, int jitterY = 0,
        int scaleX = 100, int scaleY = 100) => new()
        {
            TargetValid = targetValid,
            CanHit = canHit,
            FacingMatches = facingMatches,
            FacingAxis = facingAxis ?? Vector3.Right,
            ToTargetCenterPx = toTargetPx,
            JustHit = justHit,
            ShotJitterXPx = jitterX,
            ShotJitterYPx = jitterY,
            ShotScaleXPercent = scaleX,
            ShotScaleYPercent = scaleY,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void RiderTimerCooldownFacingRangeAndJustHit()
    {
        // ai[1] increments from 0 toward 60; no fire before 60.
        var state = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(), Ctx(new Vector3(300f, -10f, 0f)));
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertBool(state.FireThisTick).IsFalse();

        // 59 -> 60 fires Projectile 438 at 7 px/update from the +4 px
        // screen-up muzzle: target delta (300,-10) -> muzzle aim (300,-14)
        // screen-down 14 px maps to Godot -Y.
        var fireState = new MartianEnemy.Ai075State { Ai1 = 59f, Ai2 = 2 };
        fireState = MartianEnemy.StepAi075State(fireState,
            Ctx(new Vector3(300f, -10f, 0f)));
        AssertFloat(fireState.Ai1).IsEqual(-60f);
        AssertBool(fireState.FireThisTick).IsTrue();
        AssertInt(fireState.Ai2).IsEqual(2);
        double len = System.Math.Sqrt(300.0 * 300.0 + 14.0 * 14.0);
        AssertFloat(fireState.ShotVelocityPx.X).IsEqualApprox(
            (float)(300.0 / len * 7.0), 0.001f);
        AssertFloat(fireState.ShotVelocityPx.Y).IsEqualApprox(
            (float)(-14.0 / len * 7.0), 0.001f);
        AssertFloat(fireState.ShotVelocityPx.Length()).IsEqualApprox(7f, 0.001f);

        // Jitter +-50 then independent 80..120% scale; target at same Y as
        // rider is +4 px screen-down relative to the 4 px up muzzle.
        var jitter = new MartianEnemy.Ai075State { Ai1 = 59f };
        jitter = MartianEnemy.StepAi075State(jitter,
            Ctx(new Vector3(300f, 0f, 0f), jitterX: 50, jitterY: -50));
        double jlen = System.Math.Sqrt(350.0 * 350.0 + 46.0 * 46.0);
        AssertFloat(jitter.ShotVelocityPx.X).IsEqualApprox(
            (float)(350.0 / jlen * 7.0), 0.001f);
        AssertFloat(jitter.ShotVelocityPx.Y).IsEqualApprox(
            (float)(46.0 / jlen * 7.0), 0.001f);
        // Target 4 px above rider is horizontal from the muzzle; x scale 50%
        // leaves a pure X direction at speed 7.
        var scaled = new MartianEnemy.Ai075State { Ai1 = 59f };
        scaled = MartianEnemy.StepAi075State(scaled,
            Ctx(new Vector3(100f, 4f, 0f), scaleX: 50, scaleY: 200));
        AssertFloat(scaled.ShotVelocityPx.X).IsEqualApprox(7f, 0.001f);

        // Target exactly 4 px above rider equals the muzzle: zero-length aim
        // falls back to screen -UnitY -> Godot +Y (7 px).
        var fallback = new MartianEnemy.Ai075State { Ai1 = 59f };
        fallback = MartianEnemy.StepAi075State(fallback,
            Ctx(new Vector3(0f, 4f, 0f)));
        AssertBool(fallback.FireThisTick).IsTrue();
        AssertFloat(fallback.ShotVelocityPx.Y).IsEqualApprox(7f, 0.001f);
        AssertFloat(fallback.ShotVelocityPx.X).IsEqualApprox(0f, 0.001f);

        // Facing mismatch at 60 waits, updates ai[2], then fires when facing.
        var mismatch = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 59f },
            Ctx(new Vector3(300f, 0f, 0f), facingMatches: false));
        AssertFloat(mismatch.Ai1).IsEqual(60f);
        AssertBool(mismatch.FireThisTick).IsFalse();
        AssertInt(mismatch.Ai2).IsEqual(3);
        mismatch = MartianEnemy.StepAi075State(mismatch,
            Ctx(new Vector3(300f, 0f, 0f), facingMatches: true));
        AssertBool(mismatch.FireThisTick).IsTrue();
        AssertFloat(mismatch.Ai1).IsEqual(-60f);

        // justHit overrides the incremented timer to -30 and blocks fire.
        var hit = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 59f },
            Ctx(new Vector3(300f, 0f, 0f), justHit: true));
        AssertFloat(hit.Ai1).IsEqual(-30f);
        AssertBool(hit.FireThisTick).IsFalse();
        AssertInt(hit.Ai2).IsEqual(3);

        // Range < 700 strict; 700 blocks, 699 fires. No LOS/range leaves ai2.
        var range700 = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 59f, Ai2 = 4 },
            Ctx(new Vector3(700f, 0f, 0f)));
        AssertFloat(range700.Ai1).IsEqual(60f);
        AssertBool(range700.FireThisTick).IsFalse();
        AssertInt(range700.Ai2).IsEqual(4);
        var range699 = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 60f },
            Ctx(new Vector3(699f, 0f, 0f)));
        AssertBool(range699.FireThisTick).IsTrue();
        var blocked = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 60f, Ai2 = 1 },
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertBool(blocked.FireThisTick).IsFalse();
        AssertInt(blocked.Ai2).IsEqual(1);
        var invalid = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 60f, Ai2 = 1 },
            Ctx(new Vector3(100f, 0f, 0f), targetValid: false));
        AssertBool(invalid.FireThisTick).IsFalse();
        AssertInt(invalid.Ai2).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AimDirectionCodesAnd3DDiagonalShot()
    {
        // Screen-down positive values: below=+Y screen -> code 1, above -> 5,
        // diagonal below/above -> 2/4, horizontal -> 3.
        var below = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(),
            Ctx(new Vector3(0f, -100f, 0f)));
        AssertInt(below.Ai2).IsEqual(1);
        var above = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(),
            Ctx(new Vector3(0f, 100f, 0f)));
        AssertInt(above.Ai2).IsEqual(5);
        var belowDiag = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(),
            Ctx(new Vector3(100f, -100f, 0f)));
        AssertInt(belowDiag.Ai2).IsEqual(2);
        var aboveDiag = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(),
            Ctx(new Vector3(100f, 100f, 0f)));
        AssertInt(aboveDiag.Ai2).IsEqual(4);
        var horizontal = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State(),
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertInt(horizontal.Ai2).IsEqual(3);

        // 3D +Z facing axis: target (0,-96,100) relative to rider becomes
        // (0,-100,100) from the +4 Y muzzle -> velocity split equally along
        // +Z and Godot -Y.
        var diagonal = MartianEnemy.StepAi075State(
            new MartianEnemy.Ai075State { Ai1 = 59f },
            Ctx(new Vector3(0f, -96f, 100f), facingAxis: Vector3.Back));
        AssertBool(diagonal.FireThisTick).IsTrue();
        AssertFloat(diagonal.ShotVelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(diagonal.ShotVelocityPx.Z).IsEqualApprox(
            (float)(100.0 / System.Math.Sqrt(20000.0) * 7.0), 0.001f);
        AssertFloat(diagonal.ShotVelocityPx.Y).IsEqualApprox(
            (float)(100.0 / System.Math.Sqrt(20000.0) * -7.0), 0.001f);

        // Combined actor mount 391 profile metadata.
        var mount = Terraria3D.entities.enemies.Enemy.ResolveAi003FighterProfile(
            "MartianEnemy_391");
        AssertFloat(mount.BaseMaxSpeedPx).IsEqual(5f);
        AssertFloat(mount.AccelPx).IsEqual(0.25f);
        AssertFloat(mount.Drag).IsEqual(0.7f);
        AssertBool(mount.DoorPushAllowed).IsFalse();
    }
}
