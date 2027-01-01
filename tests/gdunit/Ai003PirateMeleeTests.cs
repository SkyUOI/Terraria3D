using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-PIRATE-MELEE: pure AI_003 profiles/steering for Pirate
/// Deckhand 212 and Pirate Corsair 213 (NPC.cs 9564-9587, 48689-48726,
/// 50825 Pirate invasion day exemption).
/// </summary>
[TestSuite]
public partial class Ai003PirateMeleeTests
{
    private static Enemy.Ai003FighterState State(Vector3? velocity = null) => new()
    {
        Heading = Vector3.Right,
        FacingSign = 1,
        VelocityPx = velocity ?? Vector3.Zero,
    };

    private static Enemy.Ai003FighterContext Ctx() => new()
    {
        TargetHeading = Vector3.Right,
        TargetValid = true,
        OnFloor = true,
        MovedHorizontally = true,
        HorizontalDistanceToTargetPx = 100f,
        TargetCenterDistancePx = 100f,
        LifeFraction = 1f,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void PirateMeleeProfilesMatchVanilla()
    {
        var deckhand = Enemy.ResolveAi003FighterProfile("PirateEnemy_212");
        AssertBool(deckhand.Valid).IsTrue();
        AssertFloat(deckhand.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(deckhand.AccelPx).IsEqual(0.07f);
        AssertFloat(deckhand.Drag).IsEqual(0.8f);
        AssertBool(deckhand.DoorPushAllowed).IsTrue();
        AssertBool(deckhand.DayDiscouragedImmune).IsFalse();
        AssertBool(deckhand.PirateInvasionDayExempt).IsTrue();
        AssertBool(deckhand.HasLamiaSteering).IsFalse();

        var corsair = Enemy.ResolveAi003FighterProfile("PirateEnemy_213");
        AssertBool(corsair.Valid).IsTrue();
        AssertFloat(corsair.BaseMaxSpeedPx).IsEqual(3f);
        AssertFloat(corsair.AccelPx).IsEqual(0.07f);
        AssertFloat(corsair.Drag).IsEqual(0.8f);
        AssertBool(corsair.DoorPushAllowed).IsTrue();
        AssertBool(corsair.DayDiscouragedImmune).IsFalse();
        AssertBool(corsair.PirateInvasionDayExempt).IsTrue();
        AssertBool(corsair.HasLamiaSteering).IsTrue();

        // Ranged crew 214+ use their own ranged flag; Parrot remains unaffected.
        AssertBool(Enemy.ResolveAi003FighterProfile("PirateEnemy_214").Valid).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("PirateEnemy_214").HasPirateRanged).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("PirateEnemy_252").Valid).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PirateMeleeSteeringCapsAndCorsairReversalMatchVanilla()
    {
        var deckhand = Enemy.ResolveAi003FighterProfile("PirateEnemy_212");
        var corsair = Enemy.ResolveAi003FighterProfile("PirateEnemy_213");

        // Accel .07 up to cap: Deckhand 1.95 -> 2.0; Corsair 2.95 -> 3.0.
        var deckAccel = Enemy.StepAi003FighterState(
            State(new Vector3(1.95f, 0f, 0f)), deckhand, Ctx());
        AssertFloat(deckAccel.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        var corAccel = Enemy.StepAi003FighterState(
            State(new Vector3(2.95f, 0f, 0f)), corsair, Ctx());
        AssertFloat(corAccel.VelocityPx.X).IsEqualApprox(3f, 0.0001f);

        // Grounded reversal .99 belongs only to Corsair 213 (type 213 branch):
        // Deckhand -1 + .07 = -.93; Corsair -1 * .99 + .07 = -.92.
        var deckRev = Enemy.StepAi003FighterState(
            State(new Vector3(-1f, 0f, 0f)), deckhand, Ctx());
        AssertFloat(deckRev.VelocityPx.X).IsEqualApprox(-0.93f, 0.0001f);
        var corRev = Enemy.StepAi003FighterState(
            State(new Vector3(-1f, 0f, 0f)), corsair, Ctx());
        AssertFloat(corRev.VelocityPx.X).IsEqualApprox(-0.92f, 0.0001f);

        // Over-speed grounded drag *0.8: Deckhand 3 -> 2.4; Corsair 4 -> 3.2.
        var deckDrag = Enemy.StepAi003FighterState(
            State(new Vector3(3f, 0f, 0f)), deckhand, Ctx());
        AssertFloat(deckDrag.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);
        var corDrag = Enemy.StepAi003FighterState(
            State(new Vector3(4f, 0f, 0f)), corsair, Ctx());
        AssertFloat(corDrag.VelocityPx.X).IsEqualApprox(3.2f, 0.0001f);

        // Airborne Corsair does not apply grounded reversal .99: -1 + .07 = -.93.
        var corAir = Enemy.StepAi003FighterState(
            State(new Vector3(-1f, 1f, 0f)), corsair,
            Ctx() with { OnFloor = false });
        AssertFloat(corAir.VelocityPx.X).IsEqualApprox(-0.93f, 0.0001f);
    }
}
