using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-GNOME: pure vanilla rules for Gnome 624 (AI_003 max 2.5 speed,
/// no doors, no daytime despawn, wind-petrification, 500px no-LOS slow,
/// 128px player-height stuck reset, and 8px ceiling-redirect obstacle jump).
/// </summary>
[TestSuite]
public partial class GnomeAiTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool discouraged = false, bool dayAbove = false, bool onFloor = true,
        bool attackLos = true, float targetDist = 100f, float vertDelta = 0f,
        bool remixWorld = false, bool gnomeStone = false,
        bool gnomeGround = false, bool gnomeFits = false,
        bool gnomeCeiling = false, bool torsoBlocked = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = true,
            AttackLineOfSight = attackLos,
            TargetCenterDistancePx = targetDist,
            VerticalCenterDeltaPx = vertDelta,
            RemixWorld = remixWorld,
            GnomeShouldTurnToStone = gnomeStone,
            GnomeGroundSolid = gnomeGround,
            GnomeFurnitureFits = gnomeFits,
            GnomeObstacleCeilingBlocked = gnomeCeiling,
            AheadTorsoBlocked = torsoBlocked,
            LifeFraction = 1f,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GnomeProfileAndPetrificationConditionsMatchVanilla()
    {
        var gnome = Enemy.ResolveAi003FighterProfile("Gnome");
        AssertBool(gnome.Valid).IsTrue();
        AssertBool(gnome.HasGnome).IsTrue();
        AssertFloat(gnome.BaseMaxSpeedPx).IsEqual(2.5f);
        AssertFloat(gnome.AccelPx).IsEqual(0.07f);
        AssertFloat(gnome.Drag).IsEqual(0.8f);
        AssertBool(gnome.DoorPushAllowed).IsFalse();
        AssertBool(gnome.DoorNeedsBloodMoon).IsFalse();
        AssertBool(gnome.DayDiscouragedImmune).IsFalse();
        AssertFloat(Enemy.Ai003FighterGnomeMaxSpeedPx).IsEqual(2.5f);
        AssertFloat(Enemy.Ai003FighterGnomeNoLosDistancePx).IsEqual(500f);
        AssertFloat(Enemy.Ai003FighterGnomeNoLosDrag).IsEqual(0.95f);
        AssertFloat(Enemy.Ai003FighterGnomeNoLosStopPx).IsEqual(0.1f);
        AssertFloat(Enemy.Ai003FighterGnomePlayerResetUpPx).IsEqual(128f);
        AssertFloat(Enemy.Ai003FighterGnomeJumpPx).IsEqual(8f);
        AssertFloat(Enemy.Ai003FighterGnomeRedirectSpeedPx).IsEqual(3f);

        AssertBool(Enemy.ShouldAi003GnomeTurnToStone(
            remixWorld: false, dayTime: true, remixDeepBand: false,
            inPlaceWithWind: true)).IsTrue();
        AssertBool(Enemy.ShouldAi003GnomeTurnToStone(
            remixWorld: false, dayTime: false, remixDeepBand: false,
            inPlaceWithWind: true)).IsFalse();
        AssertBool(Enemy.ShouldAi003GnomeTurnToStone(
            remixWorld: false, dayTime: true, remixDeepBand: false,
            inPlaceWithWind: false)).IsFalse();
        AssertBool(Enemy.ShouldAi003GnomeTurnToStone(
            remixWorld: true, dayTime: false, remixDeepBand: true,
            inPlaceWithWind: false)).IsTrue();
        AssertBool(Enemy.ShouldAi003GnomeTurnToStone(
            remixWorld: true, dayTime: true, remixDeepBand: false,
            inPlaceWithWind: true)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GnomePetrificationRequiresGroundAndGardenGnomeSpace()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Gnome");
        var petrified = Enemy.StepAi003FighterState(State(), profile,
            Ctx(gnomeStone: true, gnomeGround: true, gnomeFits: true));
        AssertBool(petrified.GnomePetrifyTriggered).IsTrue();
        AssertBool(petrified.DespawnEncouraged).IsFalse();
        AssertFloat(petrified.VelocityPx.X).IsEqual(0f);

        var noSpace = Enemy.StepAi003FighterState(State(), profile,
            Ctx(targetValid: false, discouraged: true, dayAbove: true,
                gnomeStone: true, gnomeGround: true, gnomeFits: false));
        AssertBool(noSpace.GnomePetrifyTriggered).IsFalse();
        AssertBool(noSpace.DespawnEncouraged).IsFalse();
        AssertFloat(noSpace.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        var noGround = Enemy.StepAi003FighterState(State(), profile,
            Ctx(targetValid: false, discouraged: true, dayAbove: true,
                gnomeStone: true, gnomeGround: false, gnomeFits: true));
        AssertBool(noGround.GnomePetrifyTriggered).IsFalse();
        AssertBool(noGround.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GnomeNoLosStallAndDaySuppressionMatchVanilla()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Gnome");

        // No LOS, >500 px, not due to petrify: ai[3]=60 and x *= .95 then
        // early return before acceleration (1 -> .95, not 1.02).
        var stall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(attackLos: false, targetDist: 600f));
        AssertFloat(stall.Ai3).IsEqual(60f);
        AssertFloat(stall.VelocityPx.X).IsEqualApprox(0.95f, 0.0001f);
        AssertBool(stall.DespawnEncouraged).IsFalse();

        // Clamp below 0.1 to exactly zero.
        var stop = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.05f, 0f, 0f)), profile,
            Ctx(attackLos: false, targetDist: 600f));
        AssertFloat(stop.VelocityPx.X).IsEqual(0f);

        // No LOS within 500 px: sets ai[3]=60 but continues normal speed.
        var near = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(attackLos: false, targetDist: 400f));
        AssertFloat(near.Ai3).IsEqual(60f);
        AssertFloat(near.VelocityPx.X).IsEqualApprox(1.07f, 0.0001f);

        // Remix ignores the no-LOS stall; player not >128 px above resets ai[3].
        var remix = Enemy.StepAi003FighterState(
            State(ai3: 45f), profile,
            Ctx(remixWorld: true, attackLos: false, targetDist: 600f,
                vertDelta: 0f));
        AssertFloat(remix.Ai3).IsEqual(0f);
        AssertFloat(remix.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Non-remix with LOS and player 127 px above still resets; exactly
        // 128 px above does not reset and keeps ai[3].
        var belowLimit = Enemy.StepAi003FighterState(
            State(ai3: 45f), profile,
            Ctx(attackLos: true, vertDelta: 127f));
        AssertFloat(belowLimit.Ai3).IsEqual(0f);
        var atLimit = Enemy.StepAi003FighterState(
            State(ai3: 45f), profile,
            Ctx(attackLos: true, vertDelta: 128f));
        AssertFloat(atLimit.Ai3).IsEqual(45f);

        // Day-surface discouraged Gnome is exempt from EncourageDespawn.
        var day = Enemy.StepAi003FighterState(State(), profile,
            Ctx(targetValid: false, discouraged: true, dayAbove: true));
        AssertBool(day.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GnomeSpeedCapObstacleJumpAndCeilingRedirectMatchVanilla()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Gnome");

        // Generic speed branch caps at 2.5: 2.49 + .07 -> 2.5.
        var capped = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2.49f, 0f, 0f)), profile,
            Ctx(targetDist: 100f));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(2.5f, 0.0001f);

        // Torso obstacle: Gnome launches at 8 px/tick (7.7 after gravity),
        // preserving horizontal speed.
        var jump = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(torsoBlocked: true));
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(1.07f, 0.0001f);
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);
        AssertBool(jump.JumpedThisTick).IsTrue();

        // Solid ceiling 8 tiles above floor: flip direction and set speed
        // to 3 px/tick toward the new facing.
        var redirect = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(torsoBlocked: true, gnomeCeiling: true));
        AssertFloat(redirect.VelocityPx.X).IsEqualApprox(-3f, 0.0001f);
        AssertFloat(redirect.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);
        AssertFloat(redirect.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertInt(redirect.FacingSign).IsEqual(-1);
        AssertBool(redirect.JumpedThisTick).IsTrue();
    }
}
